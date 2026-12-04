using CommunityToolkit.Mvvm.ComponentModel;
using xRate.Core.Currencies;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Session of the currency picker (Flyout) on top of <see cref="CurrencyPickerViewModel"/>:
/// "change the source" mode (source card) or "add a currency" mode (Add currency).
/// In add mode, the source, the favorites and the temporary currencies already present are hidden.
/// In add mode, choosing a currency shows it as a temporary (<see cref="IBoardController.ShowTemporary"/>);
/// the star of a row (<see cref="CurrencyPickerViewModel.FavoriteRequested"/>) adds it to the favorites
/// (<see cref="IBoardController.AddFavorite"/>). At a limit, <see cref="Message"/> explains it (announced) and the picker stays open.
/// In source mode, the choice is passed to <see cref="IBoardController.SetSource"/>.
/// </summary>
public sealed partial class CurrencyPickerSession : ObservableObject, IDisposable
{
    private readonly IBoardController _board;
    private readonly IAnnouncer _announcer;
    private readonly IAppTexts _texts;
    private bool _disposed;

    /// <param name="picker">Search and filters (reset on each opening).</param>
    /// <param name="board">Tableau : source, favorites, devises temporaires.</param>
    /// <param name="announcer">Announces the limit message to the screen reader.</param>
    /// <param name="texts">Localized texts (limit messages).</param>
    public CurrencyPickerSession(CurrencyPickerViewModel picker, IBoardController board, IAnnouncer announcer, IAppTexts texts)
    {
        ArgumentNullException.ThrowIfNull(picker);
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(texts);
        Picker = picker;
        _board = board;
        _announcer = announcer;
        _texts = texts;

        Picker.CurrencyChosen += OnCurrencyChosen;
        Picker.FavoriteRequested += OnFavoriteRequested;
        _board.StateChanged += OnBoardStateChanged;
    }

    /// <summary>Search, filters and displayed results.</summary>
    public CurrencyPickerViewModel Picker { get; }

    /// <summary>Effect of choosing a currency.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAddMode))]
    public partial CurrencyPickerMode Mode { get; private set; }

    /// <summary>Picker open.</summary>
    [ObservableProperty]
    public partial bool IsOpen { get; private set; }

    /// <summary>Message to display in the picker (favorites or temporary currencies limit reached); null otherwise.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string? Message { get; private set; }

    /// <summary>"Add a currency" mode.</summary>
    public bool IsAddMode => Mode == CurrencyPickerMode.AddFavorite;

    /// <summary>A message is displayed.</summary>
    public bool HasMessage => Message is not null;

    /// <summary>The favorites list is full (temporary currencies not counted).</summary>
    public bool IsFavoritesLimitReached => _board.State.FavoriteCount >= AppPreferences.MaxFavorites;

    /// <summary>Favorites and temporary currencies full: nothing more can be added (Add currency can be disabled).</summary>
    public bool IsAddLimitReached =>
        IsFavoritesLimitReached && _board.State.TemporaryCount >= TemporaryList.MaxTemporaries;

    /// <summary>Raised on closing (choice applied or <see cref="Close"/>): the view closes the Flyout and returns focus.</summary>
    public event EventHandler? Closed;

    /// <summary>Opens the picker to change the source currency (all currencies offered).</summary>
    public void OpenForSource()
    {
        if (_disposed) return;
        Open(CurrencyPickerMode.ChangeSource, excluded: null);
    }

    /// <summary>
    /// Opens the picker to add a currency (source, favorites and temporaries present hidden).
    /// Returns false if nothing more can be added (<see cref="IsAddLimitReached"/>): the picker still opens
    /// with <see cref="Message"/>, announced.
    /// </summary>
    public bool OpenForAdd()
    {
        if (_disposed) return false;
        Open(CurrencyPickerMode.AddFavorite, CurrentExclusions());
        if (!IsAddLimitReached) return true;

        ShowMessage(_texts.FavoritesLimitReached(AppPreferences.MaxFavorites));
        return false;
    }

    /// <summary>Closes the picker without changing anything (Escape, click outside).</summary>
    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        Message = null;
        Picker.ShowFavoriteAction = false;
        if (Picker.Excluded.Count > 0) Picker.SetExcluded(null);
        Closed?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Picker.CurrencyChosen -= OnCurrencyChosen;
        Picker.FavoriteRequested -= OnFavoriteRequested;
        _board.StateChanged -= OnBoardStateChanged;
    }

    /// <summary>Search and filter cleared, exclusions applied: a single computation of the results.</summary>
    private void Open(CurrencyPickerMode mode, IReadOnlyCollection<CurrencyCode>? excluded)
    {
        Mode = mode;
        Message = null;
        Picker.ShowFavoriteAction = mode == CurrencyPickerMode.AddFavorite;
        Picker.ResetAndExclude(excluded);
        IsOpen = true;
    }

    private void OnCurrencyChosen(object? sender, CurrencyInfo currency)
    {
        if (_disposed || !IsOpen) return;

        if (Mode == CurrencyPickerMode.ChangeSource)
        {
            SourceChange.Apply(_board, currency.Code);
            Close();
            return;
        }

        if (_board.ShowTemporary(currency.Code) == ShowCurrencyResult.LimitReached)
        {
            ShowMessage(_texts.TemporaryLimitReached(TemporaryList.MaxTemporaries));
            return;
        }

        // Shown / AlreadyTemporary / AlreadyFavorite (selected); IsSource / InvalidCode (normally hidden): close.
        Close();
    }

    private void OnFavoriteRequested(object? sender, CurrencyInfo currency)
    {
        if (_disposed || !IsOpen || !IsAddMode) return;

        if (_board.AddFavorite(currency.Code) == AddFavoriteResult.LimitReached)
        {
            ShowMessage(_texts.FavoritesLimitReached(AppPreferences.MaxFavorites));
            return;
        }

        // Added; AlreadyPresent / IsSource / InvalidCode (normally hidden): nothing to add, close.
        Close();
    }

    private void OnBoardStateChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(IsFavoritesLimitReached));
        OnPropertyChanged(nameof(IsAddLimitReached));
        if (IsOpen && IsAddMode) ApplyExclusionsIfChanged();
    }

    /// <summary>
    /// Follows the source, the favorites and the temporaries during add. The board publishes on each keystroke: the results
    /// are recreated (scroll and selection lost) only if the set of exclusions changed.
    /// </summary>
    private void ApplyExclusionsIfChanged()
    {
        var excluded = CurrentExclusions();
        if (excluded.SetEquals(Picker.Excluded)) return;
        Picker.SetExcluded(excluded);
    }

    /// <summary>Source, favorites and temporaries present (hidden in add mode).</summary>
    private HashSet<CurrencyCode> CurrentExclusions()
    {
        var state = _board.State;
        var excluded = new HashSet<CurrencyCode>(state.Quotes.Count + 1) { state.Source };
        foreach (var quote in state.Quotes) excluded.Add(quote.Currency.Code);
        return excluded;
    }

    private void ShowMessage(string message)
    {
        Message = message;
        _announcer.Announce(message);
    }
}
