using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Board;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;
using xRate.Presentation.Formatting;
using xRate.Presentation.Shell;
using xRate.Presentation.Windowing;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Compact window: editable source amount (same parsing and errors as the source
/// card), then a vertical list of every displayed currency (<see cref="Rows"/>: temporaries then favorites, same order
/// as the main list), the target currency (<see cref="BoardTarget"/>: selected, otherwise the first) highlighted;
/// at most <see cref="MaxVisibleRows"/> visible lines, the list scrolls beyond. Pin on top
/// (<see cref="CompactPreferences.AlwaysOnTop"/>), copy of the converted amounts, Expand and Close.
/// <see cref="CompactPreferences.RowCount"/> is ignored (kept in the JSON for compatibility).
/// Shares the <see cref="IBoardController"/> of the main window.
/// </summary>
public sealed partial class CompactViewModel : ObservableObject, IDisposable
{
    /// <summary>Largest number of visible lines; the list scrolls beyond.</summary>
    public const int MaxVisibleRows = CompactLayout.MaxVisibleRows;

    private readonly IBoardController _board;
    private readonly CopyFeedbackViewModel _copy;
    private readonly IAppTexts _texts;
    private readonly IPreferencesService _preferences;
    private readonly Func<Action<AppPreferences>, Task> _updatePreferences;
    private readonly IUiDispatcher _dispatcher;
    private readonly Action _expand;
    private readonly Action _close;
    private bool _disposed;

    /// <param name="board">Board shared with the main window.</param>
    /// <param name="copy">Clipboard and "Copied" feedback (not owned).</param>
    /// <param name="texts">Texts.</param>
    /// <param name="preferences">Preferences read (row count, pin) and change notification.</param>
    /// <param name="updatePreferences">Single preferences write point (PreferencesUpdater.UpdateAsync app-side).</param>
    /// <param name="dispatcher">UI thread (preference changes may come from elsewhere).</param>
    /// <param name="expand">"Expand" button (<see cref="ShellCoordinator.Expand"/>).</param>
    /// <param name="close">X button (<see cref="ShellCoordinator.CloseWindow"/> with <see cref="ShellWindow.Compact"/>).</param>
    public CompactViewModel(
        IBoardController board,
        CopyFeedbackViewModel copy,
        IAppTexts texts,
        IPreferencesService preferences,
        Func<Action<AppPreferences>, Task> updatePreferences,
        IUiDispatcher dispatcher,
        Action expand,
        Action close)
    {
        _board = board ?? throw new ArgumentNullException(nameof(board));
        _copy = copy ?? throw new ArgumentNullException(nameof(copy));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _preferences = preferences ?? throw new ArgumentNullException(nameof(preferences));
        _updatePreferences = updatePreferences ?? throw new ArgumentNullException(nameof(updatePreferences));
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _expand = expand ?? throw new ArgumentNullException(nameof(expand));
        _close = close ?? throw new ArgumentNullException(nameof(close));

        EmptyTitle = texts.NoFavoritesTitle;
        EmptyHelp = texts.NoFavoritesHelp;
        ExpandText = texts.CompactExpand;
        CloseText = texts.CompactClose;
        LoadPreferences(_preferences.Current);
        Apply(_board.State);

        _board.StateChanged += OnStateChanged;
        _preferences.Changed += OnPreferencesChanged;
    }

    /// <summary>Same, Expand and Close delegated to <paramref name="shell"/>.</summary>
    public CompactViewModel(
        IBoardController board,
        CopyFeedbackViewModel copy,
        IAppTexts texts,
        IPreferencesService preferences,
        Func<Action<AppPreferences>, Task> updatePreferences,
        IUiDispatcher dispatcher,
        ShellCoordinator shell)
        : this(
            board, copy, texts, preferences, updatePreferences, dispatcher,
            (shell ?? throw new ArgumentNullException(nameof(shell))).Expand,
            () => shell.CloseWindow(ShellWindow.Compact))
    {
    }

    /// <summary>"Copied" confirmation.</summary>
    public CopyFeedbackViewModel CopyFeedback => _copy;

    /// <summary>Title of the empty state ("No favorites yet").</summary>
    public string EmptyTitle { get; }

    /// <summary>Help of the empty state.</summary>
    public string EmptyHelp { get; }

    /// <summary>Tooltip and accessible name of the Expand button.</summary>
    public string ExpandText { get; }

    /// <summary>Tooltip and accessible name of the X button.</summary>
    public string CloseText { get; }

    /// <summary>Source currency.</summary>
    [ObservableProperty]
    public partial CurrencyCode SourceCode { get; private set; }

    /// <summary>Accessible name of the input ("Amount in EUR").</summary>
    [ObservableProperty]
    public partial string AmountLabel { get; private set; } = string.Empty;

    /// <summary>Text of the amount input.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasText))]
    public partial string Text { get; private set; } = string.Empty;

    /// <summary>True when there is something to clear (✕ button shown).</summary>
    public bool HasText => Text.Length > 0;

    /// <summary>Interpreted source amount; null when the input is invalid.</summary>
    [ObservableProperty]
    public partial double? Amount { get; private set; }

    /// <summary>"= 190.00" when the amount is computed from the text (multi-currency total included); empty otherwise.</summary>
    [ObservableProperty]
    public partial string ComputedAmountText { get; private set; } = string.Empty;

    /// <summary>Accessible name of <see cref="ComputedAmountText"/> ("Result: 190.00 EUR"); empty otherwise.</summary>
    [ObservableProperty]
    public partial string ComputedAmountLabel { get; private set; } = string.Empty;

    /// <summary>Error message ("Amount too high", "Can't divide by zero"); null when none.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError), nameof(VisibleRowCount))]
    public partial string? ErrorText { get; private set; }

    /// <summary>True when an error is shown.</summary>
    public bool HasError => !string.IsNullOrEmpty(ErrorText);

    /// <summary>Row of the target currency (highlighted, <see cref="CopyConvertedCommand"/>); null without currency.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFavorites), nameof(IsEmpty))]
    [NotifyCanExecuteChangedFor(nameof(CopyConvertedCommand))]
    public partial CompactRowViewModel? Target { get; private set; }

    /// <summary>Every displayed currency, in the order of the main list (temporaries then favorites).</summary>
    public ObservableCollection<CompactRowViewModel> Rows { get; } = [];

    /// <summary>True when there is at least one currency.</summary>
    public bool HasFavorites => Target is not null;

    /// <summary>True without currency (empty state shown).</summary>
    public bool IsEmpty => Target is null;

    /// <summary>Number of rows (<see cref="Rows"/>.Count).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VisibleRowCount))]
    public partial int RowCount { get; private set; }

    /// <summary>
    /// Lines the window shows: <see cref="RowCount"/> clamped to 1–<see cref="MaxVisibleRows"/> (1 = empty state), at
    /// least <see cref="CompactLayout.ErrorRows"/> while the error message replaces the list;
    /// the window height follows it (<see cref="CompactLayout.HeightFor"/>).
    /// </summary>
    public int VisibleRowCount => CompactLayout.VisibleRows(RowCount, HasError);

    /// <summary>Window kept on top (<see cref="CompactPreferences.AlwaysOnTop"/>).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PinText))]
    public partial bool IsPinned { get; private set; }

    /// <summary>Label of the pin button: "Unpin" when pinned, otherwise "Pin on top".</summary>
    public string PinText => IsPinned ? _texts.CompactUnpin : _texts.CompactPinOnTop;

    /// <summary>Task of the last preference write (tests).</summary>
    internal Task LastWrite { get; private set; } = Task.CompletedTask;

    /// <summary>Text typed in the input (TextChanged): the source becomes the driver.</summary>
    public void UpdateText(string text)
    {
        text ??= string.Empty;
        Text = text;
        _board.SetSourceText(text);
    }

    /// <summary>Empties the input in one go (✕ button), like the C key of a calculator; the currencies stay.</summary>
    public void ClearText() => UpdateText(string.Empty);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _board.StateChanged -= OnStateChanged;
        _preferences.Changed -= OnPreferencesChanged;
    }

    /// <summary>Copies the converted amount of the main line, then "Copied"; disabled when unknown.</summary>
    [RelayCommand(CanExecute = nameof(CanCopyConverted))]
    private void CopyConverted() => CopyAmount(Target?.Amount);

    /// <summary>Toggles "always on top" and writes it.</summary>
    [RelayCommand]
    private void TogglePin()
    {
        if (_disposed) return;
        bool value = !IsPinned;
        IsPinned = value;
        LastWrite = WriteAsync(p => p.Compact.AlwaysOnTop = value);
    }

    /// <summary>"Expand": back to the main window.</summary>
    [RelayCommand]
    private void Expand() => _expand();

    /// <summary>X: hides the compact window.</summary>
    [RelayCommand]
    private void Close() => _close();

    private bool CanCopyConverted() => Target?.Amount is not null;

    /// <summary>Texts (accessible names of the rows).</summary>
    internal IAppTexts Texts => _texts;

    /// <summary>Copy of a row amount (rows and main line).</summary>
    internal void CopyAmount(double? amount) => _copy.Copy(CopyTextBuilder.Amount(amount, _copy.Culture));

    private async Task WriteAsync(Action<AppPreferences> mutate)
    {
        try
        {
            await _updatePreferences(mutate);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Write failed: show the value actually stored.
            if (!_disposed) LoadPreferences(_preferences.Current);
        }
    }

    private void OnStateChanged(object? sender, EventArgs e)
    {
        if (!_disposed) Apply(_board.State);
    }

    private void OnPreferencesChanged(object? sender, EventArgs e)
    {
        if (_dispatcher.HasThreadAccess) ReloadPreferences();
        else _dispatcher.Post(ReloadPreferences);
    }

    private void ReloadPreferences()
    {
        if (_disposed) return;
        LoadPreferences(_preferences.Current);
    }

    /// <summary>Pin only: <see cref="CompactPreferences.RowCount"/> is ignored (every currency is listed).</summary>
    private void LoadPreferences(AppPreferences p)
    {
        var compact = p.Compact ?? new CompactPreferences();
        IsPinned = compact.AlwaysOnTop;
    }

    /// <summary>Projects <paramref name="state"/> (same rules as <see cref="SourceCardViewModel"/>).</summary>
    private void Apply(BoardState state)
    {
        var culture = UserCulture.Current;
        SourceCode = state.Source;
        AmountLabel = _texts.AmountIn(state.Source.Value);
        Amount = state.Amount;
        ErrorText = SourceInputErrors.MessageOf(state, _texts);
        ComputedAmountText = state.IsComputed ? ComputedAmountFormatter.Text(state, culture) : string.Empty;
        ComputedAmountLabel = state.IsComputed ? ComputedAmountFormatter.Label(state, culture, _texts) : string.Empty;

        string text = state.Driver.IsSource
            ? state.SourceText
            : AmountFormatter.Format(state.Amount, culture);
        // Same text: no assignment, so the caret of the input does not move.
        if (!string.Equals(Text, text, StringComparison.Ordinal)) Text = text;

        ApplyRows(state, culture);
    }

    private void ApplyRows(BoardState state, CultureInfo culture)
    {
        var target = BoardTarget.QuoteOf(state) ?? (state.Quotes.Count > 0 ? state.Quotes[0] : null);
        SyncRows(state.Quotes, culture);

        CompactRowViewModel? targetRow = null;
        foreach (var row in Rows)
        {
            bool isTarget = target is not null && row.Code == target.Currency.Code;
            row.IsTarget = isTarget;
            if (isTarget) targetRow = row;
        }
        Target = targetRow;
        RowCount = Rows.Count;
        CopyConvertedCommand.NotifyCanExecuteChanged();
    }

    /// <summary>
    /// Updates <see cref="Rows"/> in place: the row of a currency is kept (moved when the order changed), new
    /// currencies get a row, the others are removed.
    /// </summary>
    private void SyncRows(IReadOnlyList<FavoriteQuote> quotes, CultureInfo culture)
    {
        for (int i = 0; i < quotes.Count; i++)
        {
            var quote = quotes[i];
            int existing = IndexOfRow(quote.Currency.Code, i);
            if (existing == i)
            {
                Rows[i].Apply(quote, culture);
            }
            else if (existing > i)
            {
                Rows.Move(existing, i);
                Rows[i].Apply(quote, culture);
            }
            else
            {
                Rows.Insert(i, new CompactRowViewModel(this, quote, isTarget: false, culture));
            }
        }
        while (Rows.Count > quotes.Count) Rows.RemoveAt(Rows.Count - 1);
    }

    /// <summary>Index of the row of <paramref name="code"/> at or after <paramref name="start"/>; −1 when none.</summary>
    private int IndexOfRow(CurrencyCode code, int start)
    {
        for (int j = start; j < Rows.Count; j++)
        {
            if (Rows[j].Code == code) return j;
        }
        return -1;
    }
}
