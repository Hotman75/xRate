using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Helpers;
using xRate.Core.Services;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Sync;

/// <summary>
/// "Last sync" row: text, Offline / Update failed badge, outdated highlight, ↻ command (F5 / Ctrl+R).
/// The view calls <see cref="Update"/> every 30 s (relative time) while the window is visible;
/// sync state changes of <see cref="IRatesService"/> are followed automatically, on the UI thread.
/// State changes (not the ticking relative time) are announced, as in v1.1.
/// </summary>
public sealed partial class SyncStatusViewModel : ObservableObject, IDisposable
{
    private readonly IRatesService _rates;
    private readonly IAppTexts _texts;
    private readonly IAnnouncer _announcer;
    private readonly IUiDispatcher _dispatcher;
    private readonly TimeProvider _time;
    private readonly Func<CancellationToken, Task> _refresh;
    private readonly Func<bool> _hasRates;
    private string _lastAnnouncedState = string.Empty;
    private bool _isManualRefreshing;
    private bool _disposed;

    /// <param name="rates">Rates service (sync state, dates).</param>
    /// <param name="texts">Localized texts.</param>
    /// <param name="announcer">Screen reader announcements.</param>
    /// <param name="dispatcher">UI thread (sync events may come from any thread).</param>
    /// <param name="time">Clock.</param>
    /// <param name="refresh">Manual refresh (↻): typically <c>IBoardController.RefreshAsync</c>.</param>
    /// <param name="hasRates">True when rates are available; by default, a rates date or a sync time is known.</param>
    public SyncStatusViewModel(
        IRatesService rates,
        IAppTexts texts,
        IAnnouncer announcer,
        IUiDispatcher dispatcher,
        TimeProvider time,
        Func<CancellationToken, Task> refresh,
        Func<bool>? hasRates = null)
    {
        _rates = rates ?? throw new ArgumentNullException(nameof(rates));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _announcer = announcer ?? throw new ArgumentNullException(nameof(announcer));
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _refresh = refresh ?? throw new ArgumentNullException(nameof(refresh));
        _hasRates = hasRates ?? (() => _rates.RatesDate is not null || _rates.LastSyncUtc is not null);

        _rates.SyncStateChanged += OnSyncStateChanged;
        Update();
    }

    /// <summary>Row text.</summary>
    [ObservableProperty]
    public partial string Text { get; private set; } = string.Empty;

    /// <summary>Badge before the text.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBadge))]
    public partial SyncBadgeKind Badge { get; private set; }

    /// <summary>Badge text ("Offline", "Update failed"); empty without badge.</summary>
    [ObservableProperty]
    public partial string BadgeText { get; private set; } = string.Empty;

    /// <summary>True when the text should be highlighted as outdated.</summary>
    [ObservableProperty]
    public partial bool IsVeryStale { get; private set; }

    /// <summary>True during a refresh (progress ring shown, ↻ disabled).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanRefresh))]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    public partial bool IsSyncing { get; private set; }

    /// <summary>Name of the rates provider ("Frankfurter", or "fawazahmed0" after a fallback).</summary>
    [ObservableProperty]
    public partial string SourceName { get; private set; } = string.Empty;

    /// <summary>
    /// Footer text: "Frankfurter · Rates from 29/11 · synced 2 min ago" when rates are known and no sync runs;
    /// otherwise <see cref="Text"/> alone. Not announced (announcements keep <see cref="Text"/>, as in v1.1).
    /// </summary>
    [ObservableProperty]
    public partial string DisplayText { get; private set; } = string.Empty;

    /// <summary>True when a badge is shown.</summary>
    public bool HasBadge => Badge != SyncBadgeKind.None;

    /// <summary>True when ↻ is enabled.</summary>
    public bool CanRefresh => !IsSyncing;

    /// <summary>Recomputes the row (relative time, state).</summary>
    public void Update()
    {
        if (_disposed) return;

        bool isSyncing = _isManualRefreshing || _rates.IsSyncing;
        bool hasRates = _hasRates();
        var view = SyncStatusBuilder.Build(
            hasRates,
            isSyncing,
            _rates.LastSyncStatus,
            _rates.RatesDate,
            _rates.LastSyncUtc,
            _time.GetUtcNow().UtcDateTime,
            UserCulture.Current,
            _texts.Sync);

        Text = view.Text;
        SourceName = _rates.RatesSource ?? string.Empty;
        DisplayText = hasRates && !isSyncing && SourceName.Length > 0
            ? SourceName + _texts.Sync.Separator + view.Text
            : view.Text;
        Badge = view.Badge;
        BadgeText = view.BadgeText;
        IsVeryStale = view.IsVeryStale;
        IsSyncing = isSyncing;

        // Announce state changes only, not the relative time ticking every 30 s.
        string state = $"{isSyncing}|{view.Badge}|{hasRates}";
        if (state != _lastAnnouncedState)
        {
            _lastAnnouncedState = state;
            _announcer.Announce(view.Text);
        }
    }

    /// <summary>Manual refresh (↻, F5, Ctrl+R).</summary>
    [RelayCommand(CanExecute = nameof(CanRefresh))]
    private async Task RefreshAsync(CancellationToken ct)
    {
        _isManualRefreshing = true;
        Update();
        try
        {
            await _refresh(ct);
        }
        finally
        {
            _isManualRefreshing = false;
            Update();
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _rates.SyncStateChanged -= OnSyncStateChanged;
    }

    private void OnSyncStateChanged(object? sender, EventArgs e)
    {
        if (_dispatcher.HasThreadAccess) Update();
        else _dispatcher.Post(Update);
    }
}
