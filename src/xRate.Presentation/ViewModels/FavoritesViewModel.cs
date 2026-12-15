using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;
using xRate.Presentation.Conversions;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Favorites list: projection of <see cref="BoardState.Quotes"/>, selection (click, ↑↓) and
/// inline amount editing state machine. The only way to change the board
/// is an explicit controller call (Select, SetRowText, SetSourceText to restore), never a reaction
/// to PropertyChanged.
/// </summary>
public sealed partial class FavoritesViewModel : ObservableObject, IDisposable
{
    private readonly IBoardController _board;
    private readonly CopyFeedbackViewModel _copy;
    private readonly IAnnouncer _announcer;
    private readonly IAppTexts _texts;
    private readonly IPreferencesService? _preferences;
    private readonly IUiDispatcher? _dispatcher;
    private RowEditState? _edit;
    private bool _disposed;

    public FavoritesViewModel(IBoardController board, CopyFeedbackViewModel copy, IAnnouncer announcer, IAppTexts texts)
    {
        _board = board ?? throw new ArgumentNullException(nameof(board));
        _copy = copy ?? throw new ArgumentNullException(nameof(copy));
        _announcer = announcer ?? throw new ArgumentNullException(nameof(announcer));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
    }

    /// <summary>
    /// Same, with <see cref="ShowSparklines"/> following <see cref="AppPreferences.ShowSparklines"/>
    /// (<see cref="IPreferencesService.Changed"/>, brought back to the UI thread by <paramref name="dispatcher"/>).
    /// Compare dots of the rows (<see cref="IsCompareMode"/>).
    /// </summary>
    /// <param name="comparison">Compare choices shared with the chart; null: read-only session (dots shown, disabled).</param>
    public FavoritesViewModel(
        IBoardController board, CopyFeedbackViewModel copy, IAnnouncer announcer, IAppTexts texts,
        IPreferencesService preferences, IUiDispatcher dispatcher, ComparisonSession? comparison = null)
        : this(board, copy, announcer, texts)
    {
        _preferences = preferences ?? throw new ArgumentNullException(nameof(preferences));
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _comparison = comparison ?? new ComparisonSession(preferences, null);
        ShowSparklines = preferences.Current.ShowSparklines;
        _preferences.Changed += OnPreferencesChanged;
        _comparison.Changed += OnComparisonChanged;
    }

    /// <summary>Raised when an edit ends (validated or cancelled): the view gives focus back to the row.</summary>
    public event EventHandler<FavoriteRowViewModel>? EditEnded;

    /// <summary>Rows: temporary currencies first, then the favorites in their order.</summary>
    public ObservableCollection<FavoriteRowViewModel> Rows { get; } = [];

    /// <summary>Selected row; null when none.</summary>
    [ObservableProperty]
    public partial FavoriteRowViewModel? SelectedRow { get; private set; }

    /// <summary>Row being edited; null when none.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditing))]
    public partial FavoriteRowViewModel? EditingRow { get; private set; }

    /// <summary>Number of favorites ("Favorites · N"; temporary currencies not counted).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAdd))]
    [NotifyPropertyChangedFor(nameof(CanOpenPicker))]
    public partial int Count { get; private set; }

    /// <summary>Number of rows (favorites and temporary currencies): the list is visible as soon as it has one.</summary>
    [ObservableProperty]
    public partial int RowCount { get; private set; }

    /// <summary>
    /// 7-day mini curves shown (Settings, <see cref="AppPreferences.ShowSparklines"/>); true without preferences service.
    /// Copied to each row (<see cref="FavoriteRowViewModel.ShowSparkline"/>) for bindings inside the row template.
    /// </summary>
    [ObservableProperty]
    public partial bool ShowSparklines { get; private set; } = true;

    /// <summary>
    /// False when the favorites limit (<see cref="AppPreferences.MaxFavorites"/>) is reached. "Add currency" now follows
    /// <see cref="CanOpenPicker"/> (a temporary currency stays possible).
    /// </summary>
    public bool CanAdd => Count < AppPreferences.MaxFavorites;

    /// <summary>True while a row amount is edited.</summary>
    public bool IsEditing => EditingRow is not null;

    /// <summary>Current edit session (tests, diagnostics); null when not editing.</summary>
    public RowEditState? Edit => _edit;

    // ---------- Projection ----------

    /// <summary>Projects <paramref name="state"/>: rows reused by code (selection and edit text kept).</summary>
    internal void Apply(BoardState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var culture = UserCulture.Current;

        var existing = new Dictionary<CurrencyCode, FavoriteRowViewModel>();
        foreach (var row in Rows) existing.TryAdd(row.Code, row);

        var ordered = new List<FavoriteRowViewModel>(state.Quotes.Count);
        foreach (var quote in state.Quotes)
        {
            if (existing.Remove(quote.Currency.Code, out var row)) row.Apply(quote, culture);
            else row = new FavoriteRowViewModel(this, quote, _texts.AmountIn(quote.Currency.Code.Value), culture);
            ordered.Add(row);
        }

        SyncRows(ordered);
        Count = state.FavoriteCount;
        RowCount = Rows.Count;
        // Move up / Move down work among the favorites only (temporary currencies come first and never move).
        int temporaries = Rows.Count - state.FavoriteCount;
        for (int i = 0; i < Rows.Count; i++)
        {
            Rows[i].ShowSparkline = ShowSparklines;
            if (Rows[i].IsTemporary) Rows[i].SetPosition(0, 1);
            else Rows[i].SetPosition(i - temporaries, state.FavoriteCount);
        }
        ApplyTemporaryState(state);

        // The edited row was removed, the source changed under the edit, or the row lost its rate (no longer
        // editable; the controller already dropped its pin): the edit is dropped. No restore from here, to avoid
        // calling the controller back while it publishes.
        if (_edit is { } edit && EditingRow is { } editing
            && (!Rows.Contains(editing) || edit.EntrySnapshot.Source != state.Source || !editing.IsEditable))
        {
            EndEdit(editing, announce: false);
        }

        FavoriteRowViewModel? selected = null;
        foreach (var row in Rows)
        {
            bool isSelected = state.Selected is { } code && row.Code == code;
            row.IsSelected = isSelected;
            if (isSelected) selected = row;
        }
        SelectedRow = selected;
        RefreshCompare();
    }

    private void SyncRows(List<FavoriteRowViewModel> ordered)
    {
        for (int i = Rows.Count - 1; i >= 0; i--)
        {
            if (!ordered.Contains(Rows[i])) Rows.RemoveAt(i);
        }
        for (int i = 0; i < ordered.Count; i++)
        {
            int current = Rows.IndexOf(ordered[i]);
            if (current == i) continue;
            if (current < 0) Rows.Insert(i, ordered[i]);
            else Rows.Move(current, i);
        }
    }

    // ---------- Preferences ----------

    partial void OnShowSparklinesChanged(bool value)
    {
        foreach (var row in Rows) row.ShowSparkline = value;
    }

    private void OnPreferencesChanged(object? sender, EventArgs e)
    {
        if (_dispatcher!.HasThreadAccess) ReloadPreferences();
        else _dispatcher.Post(ReloadPreferences);
    }

    private void ReloadPreferences()
    {
        if (_disposed || _preferences is null) return;
        ShowSparklines = _preferences.Current.ShowSparklines;
        RefreshCompare();
    }

    /// <summary>Stops following the preferences.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_preferences is not null) _preferences.Changed -= OnPreferencesChanged;
        if (_comparison is not null) _comparison.Changed -= OnComparisonChanged;
    }

    // Management (Remove, Move up / down): FavoritesViewModel.Management.cs.

    // ---------- Selection ----------

    /// <summary>Selects <paramref name="row"/> (an edit in another row loses focus first).</summary>
    public void Select(FavoriteRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (EditingRow is { } editing && editing != row) LoseFocus(editing);
        if (!row.IsSelected) _board.Select(row.Code);
    }

    /// <summary>↓: selects the next row (first when none; stays on the last). Ignored while editing.</summary>
    [RelayCommand]
    private void SelectNext() => MoveSelection(+1);

    /// <summary>↑: selects the previous row (last when none; stays on the first). Ignored while editing.</summary>
    [RelayCommand]
    private void SelectPrevious() => MoveSelection(-1);

    private void MoveSelection(int delta)
    {
        if (IsEditing || Rows.Count == 0) return;

        int index = SelectedRow is { } selected ? Rows.IndexOf(selected) : -1;
        int target = index < 0
            ? (delta > 0 ? 0 : Rows.Count - 1)
            : Math.Clamp(index + delta, 0, Rows.Count - 1);
        if (target == index) return;
        _board.Select(Rows[target].Code);
    }

    /// <summary>Click / tap on a row amount: edits the selected row, otherwise selects the row.</summary>
    public void TapAmount(FavoriteRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (row.IsSelected) BeginEdit(row);
        else Select(row);
    }

    /// <summary>Double-click / double-tap: selection + edit.</summary>
    public void DoubleTap(FavoriteRowViewModel row) => BeginEdit(row);

    /// <summary>
    /// Keyboard on the selected row: F2 / Enter (<paramref name="initialText"/> null) or a typed digit
    /// (replaces the text). False when no row is selected or it is not editable.
    /// </summary>
    public bool EditSelected(string? initialText = null) =>
        SelectedRow is { } row && BeginEdit(row, initialText);

    // ---------- Edit state machine ----------

    /// <summary>
    /// Starts editing <paramref name="row"/> (selecting it if needed). The text is the formatted amount, entirely
    /// selected; <paramref name="initialText"/> replaces it (typed digit) and is applied at once.
    /// False for a row without rate.
    /// </summary>
    public bool BeginEdit(FavoriteRowViewModel row, string? initialText = null)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (!row.IsEditable) return false;

        if (EditingRow == row)
        {
            if (initialText is not null) UpdateEditText(row, initialText);
            return true;
        }

        if (EditingRow is { } other) LoseFocus(other);
        if (!row.IsSelected) _board.Select(row.Code);

        string entryText = AmountFormatter.FormatEditable(row.Amount, UserCulture.Current);
        _edit = new RowEditState(row.Code, entryText, _board.State);
        row.EditText = entryText;
        row.HasEditError = false;
        row.SelectAllOnEdit = initialText is null;
        row.IsEditing = true;
        EditingRow = row;

        if (initialText is not null) UpdateEditText(row, initialText);
        return true;
    }

    /// <summary>
    /// Text typed in the edited row: recalculates the board when valid; an empty or invalid text keeps the last valid
    /// calculation. The entry text, unchanged, recalculates nothing.
    /// </summary>
    public void UpdateEditText(FavoriteRowViewModel row, string text)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (_edit is not { } edit || EditingRow != row) return;

        text ??= string.Empty;
        row.EditText = text;
        if (edit.IsUnchanged(text) || edit.IsApplied(text) || string.IsNullOrWhiteSpace(text)) return;

        if (_board.SetRowText(row.Code, text))
        {
            edit.MarkApplied(text);
            row.HasEditError = false;
        }
    }

    /// <summary>Enter: validates; an invalid text keeps the row in edit mode with an error. True when the edit ended.</summary>
    public bool CommitEdit(FavoriteRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (_edit is null || EditingRow != row) return false;

        switch (TryValidate(row))
        {
            case Validation.Unchanged:
                EndEdit(row, announce: false);
                return true;
            case Validation.Applied:
                EndEdit(row, announce: true);
                return true;
            default:
                row.HasEditError = true;
                return false;
        }
    }

    /// <summary>Escape: restores the board as it was when editing started, then leaves edit mode.</summary>
    public void CancelEdit(FavoriteRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (_edit is not { } edit || EditingRow != row) return;

        if (edit.IsModified) Restore(edit.EntrySnapshot);
        EndEdit(row, announce: false);
    }

    /// <summary>Focus lost: validates when valid and modified, otherwise cancels.</summary>
    public void LoseFocus(FavoriteRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (_edit is null || EditingRow != row) return;

        switch (TryValidate(row))
        {
            case Validation.Unchanged:
                EndEdit(row, announce: false);
                break;
            case Validation.Applied:
                EndEdit(row, announce: true);
                break;
            default:
                CancelEdit(row);
                break;
        }
    }

    /// <summary>
    /// Ends the edit in progress, if any, without validating, restoring nor announcing: the caller is about to replace
    /// the amount (a later focus loss would otherwise bring the previous one back).
    /// </summary>
    public void DropEdit()
    {
        if (EditingRow is { } editing) EndEdit(editing, announce: false);
    }

    private enum Validation { Unchanged, Applied, Invalid }

    private Validation TryValidate(FavoriteRowViewModel row)
    {
        var edit = _edit!;
        string text = row.EditText;
        if (edit.IsUnchanged(text)) return Validation.Unchanged;
        if (edit.IsApplied(text)) return Validation.Applied;
        if (string.IsNullOrWhiteSpace(text) || !_board.SetRowText(row.Code, text)) return Validation.Invalid;
        edit.MarkApplied(text);
        return Validation.Applied;
    }

    private void Restore(BoardState snapshot)
    {
        if (snapshot.Driver is { PinnedRow: { } pinned, PinnedAmount: { } amount })
            _board.SetRowText(pinned, RoundTripAmountFormatter.Format(amount, UserCulture.Current));
        else
            _board.SetSourceText(snapshot.SourceText);
    }

    private void EndEdit(FavoriteRowViewModel row, bool announce)
    {
        _edit = null;
        row.IsEditing = false;
        row.HasEditError = false;
        row.SelectAllOnEdit = false;
        EditingRow = null;

        if (announce) Announce(row);
        EditEnded?.Invoke(this, row);
    }

    private void Announce(FavoriteRowViewModel row)
    {
        var state = _board.State;
        double? typed = state.Driver.PinnedRow == row.Code ? state.Driver.PinnedAmount : row.Amount;
        CultureInfo culture = UserCulture.Current;
        _announcer.Announce(_texts.AmountEquals(
            AmountFormatter.FormatCompact(typed, culture), row.Code.Value,
            AmountFormatter.FormatCompact(state.Amount, culture), state.Source.Value));
    }

    // ---------- Copy ----------

    /// <summary>Copy button / row menu: current value of the row (amount, amount + code, rate), then "Copied".</summary>
    public bool Copy(FavoriteRowViewModel row, CopyKind kind)
    {
        ArgumentNullException.ThrowIfNull(row);
        return _copy.Copy(CopyTextBuilder.Build(kind, row.Amount, row.Rate, row.Code, _copy.Culture));
    }

    /// <summary>
    /// Rates information of the receipts (<see cref="CopyReceipt"/>): date of the current rates, provider name, local
    /// time. Set by the owner (<see cref="MainViewModel"/>); by default no rates date, no source, no time.
    /// </summary>
    public Func<ReceiptRatesInfo>? ReceiptInfo { get; set; }

    /// <summary>Row menu "Copy receipt": dated receipt of the row's conversion, then "Copied". False when the row has no amount.</summary>
    public bool CopyReceipt(FavoriteRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        ReceiptRatesInfo info = ReceiptInfo?.Invoke() ?? ReceiptRatesInfo.None;
        ConversionReceipt? receipt = ConversionReceipts.FromBoardRow(_board.State, row.Code, info.RatesDate, info.RatesSource, info.Now);
        if (receipt is null) return false;
        return _copy.Copy(ConversionReceiptFormatter.Format(receipt, new AppConversionReceiptTexts(_texts), UserCulture.Current));
    }

    /// <summary>
    /// Ctrl+C: while editing, the selection of the field (<paramref name="editSelection"/>) or its whole text;
    /// otherwise the amount of the selected row. False when nothing was copied.
    /// </summary>
    public bool CopyShortcut(string? editSelection = null)
    {
        if (EditingRow is { } editing)
            return _copy.Copy(string.IsNullOrEmpty(editSelection) ? editing.EditText : editSelection);
        return SelectedRow is { } selected && Copy(selected, CopyKind.Amount);
    }
}
