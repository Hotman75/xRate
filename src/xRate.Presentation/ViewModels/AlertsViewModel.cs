using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Alerts;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Alerts;
using xRate.Presentation.Board;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// "Rate alerts" (Settings section and favorite flyout): list of the alerts, status of the background check and
/// notifications, creation and editing (<see cref="AlertEditorViewModel"/>), on/off and deletion.
/// <list type="bullet">
/// <item>Every write goes through <see cref="IAlertManager"/> (cross-process lock), then the background task is
/// resynchronized (<see cref="AlertScheduleSynchronizer"/>) and the list reloaded.</item>
/// <item>The list follows <see cref="IAlertManager.Changed"/> (any thread, brought back to the UI thread).</item>
/// <item>Current rate of a pair: <c>rateLookup</c> when given, otherwise the rows of the board (source → favorite).</item>
/// </list>
/// </summary>
public sealed partial class AlertsViewModel : ObservableObject, IDisposable
{
    private readonly IAlertManager _alerts;
    private readonly IBoardController _board;
    private readonly AlertScheduleSynchronizer _schedule;
    private readonly IAlertNotifier _notifier;
    private readonly IAnnouncer _announcer;
    private readonly IUiDispatcher _dispatcher;
    private readonly IAppTexts _texts;
    private readonly Func<string, string, double?>? _rateLookup;
    private int _loadVersion;
    private bool _disposed;

    /// <param name="alerts">Alert writes (under the alerts lock) and reads.</param>
    /// <param name="board">Displayed pair and its rates.</param>
    /// <param name="schedule">Background task registration, resynchronized after each write.</param>
    /// <param name="notifier">Availability of the notifications (status text).</param>
    /// <param name="announcer">Screen reader announcements ("Alert saved", "Alert deleted").</param>
    /// <param name="dispatcher">UI thread (alert and schedule events may come from any thread).</param>
    /// <param name="texts">Localized texts.</param>
    /// <param name="rateLookup">
    /// Optional rate of 1 base in quote from the shared cache (null when unknown), for pairs that are not on the
    /// board; the board rows are used when null or when it has no rate.
    /// </param>
    public AlertsViewModel(
        IAlertManager alerts,
        IBoardController board,
        AlertScheduleSynchronizer schedule,
        IAlertNotifier notifier,
        IAnnouncer announcer,
        IUiDispatcher dispatcher,
        IAppTexts texts,
        Func<string, string, double?>? rateLookup = null)
    {
        ArgumentNullException.ThrowIfNull(alerts);
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(schedule);
        ArgumentNullException.ThrowIfNull(notifier);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(dispatcher);
        ArgumentNullException.ThrowIfNull(texts);
        _alerts = alerts;
        _board = board;
        _schedule = schedule;
        _notifier = notifier;
        _announcer = announcer;
        _dispatcher = dispatcher;
        _texts = texts;
        _rateLookup = rateLookup;

        _alerts.Changed += OnAlertsChanged;
        _schedule.AccessChanged += OnAccessChanged;
        _board.StateChanged += OnBoardStateChanged;
        UpdateCanAdd();
        UpdateStatus();
    }

    /// <summary>Raised when an editor opens (creation or editing): the view shows it.</summary>
    public event EventHandler<AlertEditorViewModel>? EditorRequested;

    /// <summary>Alerts, in the order of alerts.json.</summary>
    public ObservableCollection<AlertItemViewModel> Items { get; } = [];

    /// <summary>True when there is at least one alert (otherwise the empty state is shown).</summary>
    [ObservableProperty]
    public partial bool HasItems { get; private set; }

    /// <summary>"New alert" enabled: below <see cref="AlertValidator.MaxAlerts"/> and a pair is displayed.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(NewAlertCommand))]
    public partial bool CanAdd { get; private set; }

    /// <summary>Notifications off, or background checks refused; empty when everything works (or no alert).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatus))]
    public partial string StatusText { get; private set; } = string.Empty;

    /// <summary>True when <see cref="StatusText"/> is shown.</summary>
    public bool HasStatus => StatusText.Length > 0;

    /// <summary>Open editor; null when none.</summary>
    [ObservableProperty]
    public partial AlertEditorViewModel? Editor { get; private set; }

    /// <summary>
    /// <see cref="Editor"/> when it was opened from the Settings section ("New alert", Edit of an item); null when
    /// none is open or when it comes from the favorite menu (<see cref="BeginCreate(CurrencyCode)"/>, shown in a
    /// Flyout by the main screen). The section shows only this one, so one editor never appears in two places.
    /// </summary>
    [ObservableProperty]
    public partial AlertEditorViewModel? InlineEditor { get; private set; }

    // ---------- Loading ----------

    /// <summary>Reloads the alerts (opening of the section, external change). Never throws.</summary>
    public async Task LoadAsync(CancellationToken ct = default)
    {
        if (_disposed) return;
        int version = ++_loadVersion;

        IReadOnlyList<RateAlert> alerts;
        try
        {
            alerts = await _alerts.ListAsync(ct);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"AlertsViewModel: alerts not loaded: {ex.Message}");
            return;
        }

        if (_disposed || version != _loadVersion) return;
        Apply(alerts);
    }

    private void Apply(IReadOnlyList<RateAlert> alerts)
    {
        var culture = UserCulture.Current;
        var existing = new Dictionary<Guid, AlertItemViewModel>();
        foreach (var item in Items) existing.TryAdd(item.Id, item);

        var ordered = new List<AlertItemViewModel>(alerts.Count);
        foreach (var alert in alerts)
        {
            if (existing.Remove(alert.Id, out var item)) item.Apply(alert, culture);
            else item = new AlertItemViewModel(this, alert, _texts, culture);
            ordered.Add(item);
        }

        for (int i = Items.Count - 1; i >= 0; i--)
        {
            if (!ordered.Contains(Items[i])) Items.RemoveAt(i);
        }
        for (int i = 0; i < ordered.Count; i++)
        {
            int current = Items.IndexOf(ordered[i]);
            if (current == i) continue;
            if (current < 0) Items.Insert(i, ordered[i]);
            else Items.Move(current, i);
        }

        HasItems = Items.Count > 0;
        UpdateCanAdd();
        UpdateStatus();
    }

    /// <summary>Recomputes <see cref="StatusText"/> (notifications may have been turned on or off in Windows).</summary>
    public void RefreshStatus() => UpdateStatus();

    private void UpdateStatus()
    {
        if (Items.Count == 0) StatusText = string.Empty;
        else if (!_notifier.IsAvailable) StatusText = _texts.AlertsNotificationsOff;
        else if (_schedule.LastAccess == BackgroundAccess.Denied) StatusText = _texts.AlertsBackgroundOff;
        else StatusText = string.Empty;
    }

    private void UpdateCanAdd() =>
        CanAdd = AlertValidator.CanAdd(Items.Count) && BoardTarget.CodeOf(_board.State) is not null;

    // ---------- Editor ----------

    /// <summary>
    /// Opens the editor for the pair source → <paramref name="quote"/> (menu of a favorite), threshold prefilled
    /// with the current rate. Null (and "up to 50 alerts" announced) when the list is full; null when
    /// <paramref name="quote"/> is the source.
    /// </summary>
    /// <remarks>Favorite menu origin: <see cref="InlineEditor"/> stays null (the caller shows it in a Flyout).</remarks>
    public AlertEditorViewModel? BeginCreate(CurrencyCode quote) => BeginCreate(quote, inline: false);

    private AlertEditorViewModel? BeginCreate(CurrencyCode quote, bool inline) => BeginCreate(_board.State.Source, quote, inline);

    private AlertEditorViewModel? BeginCreate(CurrencyCode source, CurrencyCode quote, bool inline)
    {
        if (_disposed || quote.IsEmpty) return null;
        if (quote == source) return null;
        if (!AlertValidator.CanAdd(Items.Count))
        {
            _announcer.Announce(_texts.AlertErrorTooMany);
            return null;
        }

        return Open(new AlertEditorViewModel(
            this, _texts, UserCulture.Current, source, quote, RateOf(source, quote), existing: null), inline);
    }

    /// <summary>
    /// "New alert": editor for the displayed pair (selected favorite, otherwise the first). Null without pair.
    /// Settings section origin (<see cref="InlineEditor"/>).
    /// </summary>
    public AlertEditorViewModel? BeginCreateForSelection() =>
        BoardTarget.CodeOf(_board.State) is { } quote ? BeginCreate(quote, inline: true) : null;

    [RelayCommand(CanExecute = nameof(CanAdd))]
    private void NewAlert() => BeginCreateForSelection();

    /// <summary>
    /// Edit: opens the editor on <paramref name="item"/> (current threshold, direction and option). Settings
    /// section origin (<see cref="InlineEditor"/>).
    /// </summary>
    public AlertEditorViewModel? BeginEdit(AlertItemViewModel item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (_disposed) return null;

        var alert = item.Alert;
        if (!CurrencyCode.TryParse(alert.Base, out var @base) || !CurrencyCode.TryParse(alert.Quote, out var quote))
            return null;

        return Open(new AlertEditorViewModel(
            this, _texts, UserCulture.Current, @base, quote, RateOf(@base, quote), alert), inline: true);
    }

    /// <summary>
    /// Cancels <see cref="InlineEditor"/> (the Settings section is closing: an editor left open there would be
    /// invisible yet still open); an editor of the favorite menu is left alone.
    /// </summary>
    public void CancelInlineEditor() => InlineEditor?.CancelCommand.Execute(null);

    private AlertEditorViewModel Open(AlertEditorViewModel editor, bool inline)
    {
        Editor?.CancelCommand.Execute(null);
        editor.Closed += OnEditorClosed;
        Editor = editor;
        InlineEditor = inline ? editor : null;
        EditorRequested?.Invoke(this, editor);
        return editor;
    }

    private void OnEditorClosed(object? sender, EventArgs e)
    {
        if (sender is not AlertEditorViewModel editor) return;
        editor.Closed -= OnEditorClosed;
        if (InlineEditor == editor) InlineEditor = null;
        if (Editor == editor) Editor = null;
    }

    // ---------- Writes ----------

    /// <summary>
    /// Save of <paramref name="editor"/>: add or update, then "Alert saved", task resynchronized, list reloaded.
    /// Null when the write failed (lock timeout, I/O).
    /// </summary>
    internal async Task<AlertValidationError?> SaveAsync(AlertEditorViewModel editor, AlertDraft draft)
    {
        AlertSaveResult result;
        try
        {
            result = editor.AlertId is { } id
                ? await _alerts.UpdateAsync(id, draft, editor.CurrentRate, CancellationToken.None)
                : await _alerts.AddAsync(draft, editor.CurrentRate, CancellationToken.None);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"AlertsViewModel: alert not saved: {ex.Message}");
            return null;
        }

        if (result.Error != AlertValidationError.None) return result.Error;

        _announcer.Announce(_texts.AlertSaved);
        await AfterWriteAsync();
        return AlertValidationError.None;
    }

    /// <summary>Delete button of an item (closes an editor open on the same alert).</summary>
    public async Task DeleteAsync(AlertItemViewModel item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (Editor is { } editor && editor.AlertId == item.Id) editor.CancelCommand.Execute(null);
        await DeleteByIdAsync(item.Id);
    }

    /// <summary>Deletes the alert <paramref name="id"/>, announces "Alert deleted". False when not deleted.</summary>
    internal async Task<bool> DeleteByIdAsync(Guid id)
    {
        bool deleted;
        try
        {
            deleted = await _alerts.DeleteAsync(id, CancellationToken.None);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"AlertsViewModel: alert not deleted: {ex.Message}");
            deleted = false;
        }

        if (deleted) _announcer.Announce(_texts.AlertDeleted);
        await AfterWriteAsync();
        return deleted;
    }

    /// <summary>
    /// Switch of an item: turns the alert on (side recomputed from the current rate) or off. On failure the list is
    /// reloaded, which puts the switch back.
    /// </summary>
    public async Task SetEnabledAsync(AlertItemViewModel item, bool enabled)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (_disposed) return;
        if (item.Alert.IsEnabled == enabled && item.IsEnabled == enabled) return;

        var alert = item.Alert;
        try
        {
            await _alerts.SetEnabledAsync(item.Id, enabled, RateOf(alert.Base, alert.Quote), CancellationToken.None);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"AlertsViewModel: alert not switched: {ex.Message}");
        }
        await AfterWriteAsync();
    }

    private async Task AfterWriteAsync()
    {
        try
        {
            await _schedule.SyncAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"AlertsViewModel: schedule not synchronized: {ex.Message}");
        }
        await LoadAsync();
    }

    // ---------- Rates ----------

    /// <summary>Rate of 1 <paramref name="base"/> in <paramref name="quote"/>; null when unknown.</summary>
    internal double? RateOf(string @base, string quote)
    {
        if (!CurrencyCode.TryParse(@base, out var b) || !CurrencyCode.TryParse(quote, out var q)) return null;
        return RateOf(b, q);
    }

    private double? RateOf(CurrencyCode @base, CurrencyCode quote)
    {
        var state = _board.State;
        if (state.Source == @base && RowRate(state, quote) is { } direct) return direct;
        if (state.Source == quote && RowRate(state, @base) is { } inverse) return 1 / inverse;

        if (_rateLookup is not null)
        {
            try
            {
                if (_rateLookup(@base.Value, quote.Value) is { } r && AlertEvaluator.IsValidRate(r)) return r;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"AlertsViewModel: rate lookup failed: {ex.Message}");
            }
        }
        return null;
    }

    private static double? RowRate(BoardState state, CurrencyCode code)
    {
        foreach (var row in state.Quotes)
        {
            if (row.Currency.Code == code)
                return row.MarketRate is { } r && AlertEvaluator.IsValidRate(r) ? r : null; // market: alerts ignore fees
        }
        return null;
    }

    // ---------- Events ----------

    private void OnAlertsChanged(object? sender, EventArgs e) => OnUiThread(() => _ = LoadAsync());

    private void OnAccessChanged(object? sender, EventArgs e) => OnUiThread(UpdateStatus);

    private void OnBoardStateChanged(object? sender, EventArgs e) => UpdateCanAdd();

    private void OnUiThread(Action action)
    {
        if (_dispatcher.HasThreadAccess) Run();
        else _dispatcher.Post(Run);

        void Run()
        {
            if (!_disposed) action();
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _alerts.Changed -= OnAlertsChanged;
        _schedule.AccessChanged -= OnAccessChanged;
        _board.StateChanged -= OnBoardStateChanged;
    }
}
