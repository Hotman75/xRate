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

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Compact window: editable source amount (same parsing and errors as the source card), main line =
/// target favorite (<see cref="BoardTarget"/>: selected, otherwise the first), then up to
/// <see cref="RowCount"/> − 1 other favorites; pin on top (<see cref="CompactPreferences.AlwaysOnTop"/>),
/// copy of the converted amount, Expand and Close. Shares the <see cref="IBoardController"/> of the main window.
/// </summary>
public sealed partial class CompactViewModel : ObservableObject, IDisposable
{
    /// <summary>Smallest number of lines (main line included).</summary>
    public const int MinRowCount = 1;

    /// <summary>Largest number of lines (main line included).</summary>
    public const int MaxRowCount = AppPreferences.MaxFavorites;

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
    public partial string Text { get; private set; } = string.Empty;

    /// <summary>Interpreted source amount; null when the input is invalid.</summary>
    [ObservableProperty]
    public partial double? Amount { get; private set; }

    /// <summary>Error message ("Amount too high", "Can't divide by zero"); null when none.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorText { get; private set; }

    /// <summary>True when an error is shown.</summary>
    public bool HasError => !string.IsNullOrEmpty(ErrorText);

    /// <summary>Main line (target favorite); null without favorite.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFavorites), nameof(IsEmpty))]
    [NotifyCanExecuteChangedFor(nameof(CopyConvertedCommand))]
    public partial CompactRowViewModel? Target { get; private set; }

    /// <summary>Other favorites, in order, at most <see cref="RowCount"/> − 1.</summary>
    public ObservableCollection<CompactRowViewModel> OtherRows { get; } = [];

    /// <summary>True when there is at least one favorite.</summary>
    public bool HasFavorites => Target is not null;

    /// <summary>True without favorite (empty state shown).</summary>
    public bool IsEmpty => Target is null;

    /// <summary>Number of lines (main line included), <see cref="CompactPreferences.RowCount"/> clamped to 1–12.</summary>
    [ObservableProperty]
    public partial int RowCount { get; private set; }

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

    /// <summary>Copy of a row amount (rows and main line).</summary>
    internal void CopyAmount(double? amount) => _copy.Copy(CopyTextBuilder.Amount(amount, UserCulture.Current));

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
        int before = RowCount;
        LoadPreferences(_preferences.Current);
        if (RowCount != before) ApplyRows(_board.State, UserCulture.Current);
    }

    private void LoadPreferences(AppPreferences p)
    {
        var compact = p.Compact ?? new CompactPreferences();
        RowCount = Math.Clamp(compact.RowCount, MinRowCount, MaxRowCount);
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
        if (target is null)
        {
            Target = null;
        }
        else if (Target is { } current && current.Code == target.Currency.Code)
        {
            current.Apply(target, culture);
        }
        else
        {
            Target = new CompactRowViewModel(this, target, isTarget: true, culture);
        }
        CopyConvertedCommand.NotifyCanExecuteChanged();

        var others = new List<FavoriteQuote>();
        if (target is not null)
        {
            foreach (var quote in state.Quotes)
            {
                if (others.Count >= RowCount - 1) break;
                if (quote.Currency.Code != target.Currency.Code) others.Add(quote);
            }
        }
        SyncOtherRows(others, culture);
    }

    /// <summary>Updates <see cref="OtherRows"/> in place (rows of the same currency are kept).</summary>
    private void SyncOtherRows(List<FavoriteQuote> quotes, CultureInfo culture)
    {
        for (int i = 0; i < quotes.Count; i++)
        {
            var quote = quotes[i];
            if (i < OtherRows.Count && OtherRows[i].Code == quote.Currency.Code)
            {
                OtherRows[i].Apply(quote, culture);
            }
            else if (i < OtherRows.Count)
            {
                OtherRows[i] = new CompactRowViewModel(this, quote, isTarget: false, culture);
            }
            else
            {
                OtherRows.Add(new CompactRowViewModel(this, quote, isTarget: false, culture));
            }
        }
        while (OtherRows.Count > quotes.Count) OtherRows.RemoveAt(OtherRows.Count - 1);
    }
}
