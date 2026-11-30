using CommunityToolkit.Mvvm.ComponentModel;
using xRate.Core.Services;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;
using xRate.Presentation.Sync;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Main screen: source card, favorites, "last sync" row and copy confirmation,
/// all projected from <see cref="IBoardController.State"/>.
/// </summary>
public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly IBoardController _board;
    private bool _disposed;

    public MainViewModel(
        IBoardController board,
        IRatesService rates,
        IClipboardService clipboard,
        IAnnouncer announcer,
        IUiDispatcher dispatcher,
        IAppTexts texts,
        TimeProvider time)
    {
        _board = board ?? throw new ArgumentNullException(nameof(board));
        ArgumentNullException.ThrowIfNull(rates);

        CopyFeedback = new CopyFeedbackViewModel(clipboard, texts, announcer, dispatcher, time);
        Source = new SourceCardViewModel(board, CopyFeedback, texts);
        Favorites = new FavoritesViewModel(board, CopyFeedback, announcer, texts);
        Sync = new SyncStatusViewModel(
            rates, texts, announcer, dispatcher, time, board.RefreshAsync,
            () => HasCrossRates(board.State) || rates.RatesDate is not null || rates.LastSyncUtc is not null);

        _board.StateChanged += OnStateChanged;
        Apply(_board.State);
    }

    /// <summary>Source card.</summary>
    public SourceCardViewModel Source { get; }

    /// <summary>Favorites list.</summary>
    public FavoritesViewModel Favorites { get; }

    /// <summary>"Last sync" row and ↻.</summary>
    public SyncStatusViewModel Sync { get; }

    /// <summary>"Copied" confirmation.</summary>
    public CopyFeedbackViewModel CopyFeedback { get; }

    /// <summary>Ctrl+C on the main screen (see <see cref="FavoritesViewModel.CopyShortcut"/>).</summary>
    public bool CopyShortcut(string? editSelection = null) => Favorites.CopyShortcut(editSelection);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _board.StateChanged -= OnStateChanged;
        Sync.Dispose();
        CopyFeedback.Dispose();
    }

    private void OnStateChanged(object? sender, EventArgs e)
    {
        if (_disposed) return;
        Apply(_board.State);
        Sync.Update();
    }

    private void Apply(BoardState state)
    {
        Source.Apply(state);
        Favorites.Apply(state);
    }

    private static bool HasCrossRates(BoardState state)
    {
        foreach (var quote in state.Quotes)
        {
            if (quote.Rate is not null && quote.Currency.Code != state.Source) return true;
        }
        return false;
    }
}
