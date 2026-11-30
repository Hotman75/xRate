using CommunityToolkit.Mvvm.ComponentModel;
using xRate.Core.Services;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;
using xRate.Presentation.Sync;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Main screen: source card, favorites, "last sync" row and copy confirmation,
/// all projected from <see cref="IBoardController.State"/>; with <see cref="MainViewModelServices"/>,
/// also the chart, the currency picker, the settings and the default pair.
/// </summary>
public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly IBoardController _board;
    private readonly SourceResultAnnouncer _resultAnnouncer;
    private bool _disposed;

    /// <summary>
    /// Base screen (source card, favorites, sync, copy): <see cref="Chart"/>, <see cref="Picker"/>,
    /// <see cref="Settings"/> and <see cref="DefaultPair"/> stay null. Kept for compatibility.
    /// </summary>
    public MainViewModel(
        IBoardController board,
        IRatesService rates,
        IClipboardService clipboard,
        IAnnouncer announcer,
        IUiDispatcher dispatcher,
        IAppTexts texts,
        TimeProvider time)
        : this(board, rates, clipboard, announcer, dispatcher, texts, time, services: null)
    {
    }

    /// <summary>Full main screen (phase 3).</summary>
    /// <param name="services">Chart, picker, settings and default pair services; null: base screen.</param>
    public MainViewModel(
        IBoardController board,
        IRatesService rates,
        IClipboardService clipboard,
        IAnnouncer announcer,
        IUiDispatcher dispatcher,
        IAppTexts texts,
        TimeProvider time,
        MainViewModelServices? services)
    {
        _board = board ?? throw new ArgumentNullException(nameof(board));
        ArgumentNullException.ThrowIfNull(rates);

        CopyFeedback = new CopyFeedbackViewModel(clipboard, texts, announcer, dispatcher, time);
        Sync = new SyncStatusViewModel(
            rates, texts, announcer, dispatcher, time, board.RefreshAsync,
            () => HasCrossRates(board.State) || rates.RatesDate is not null || rates.LastSyncUtc is not null);

        if (services is null)
        {
            Source = new SourceCardViewModel(board, CopyFeedback, texts);
            Favorites = new FavoritesViewModel(board, CopyFeedback, announcer, texts);
        }
        else
        {
            Source = new SourceCardViewModel(board, CopyFeedback, texts, services.Catalog);
            Favorites = new FavoritesViewModel(board, CopyFeedback, announcer, texts, services.Preferences, dispatcher);
            Chart = new ChartViewModel(
                board, services.History, services.Preferences, services.UpdatePreferences, dispatcher, texts: texts);
            Picker = new CurrencyPickerSession(new CurrencyPickerViewModel(services.Catalog), board, announcer, texts);
            Settings = new SettingsViewModel(services.Preferences, services.UpdatePreferences, dispatcher);
            DefaultPair = new DefaultPairViewModel(board, services.DefaultPairs, announcer, texts);
        }

        _resultAnnouncer = new SourceResultAnnouncer(board.State, () => _board.State, announcer, dispatcher, texts, time);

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

    /// <summary>History chart of the current pair; null on the base screen.</summary>
    public ChartViewModel? Chart { get; }

    /// <summary>Currency picker (change the source / add a favorite); null on the base screen.</summary>
    public CurrencyPickerSession? Picker { get; }

    /// <summary>Settings panel; null on the base screen.</summary>
    public SettingsViewModel? Settings { get; }

    /// <summary>Default pair (Set / Reset, source card menu); null on the base screen.</summary>
    public DefaultPairViewModel? DefaultPair { get; }

    /// <summary>Ctrl+C on the main screen (see <see cref="FavoritesViewModel.CopyShortcut"/>).</summary>
    public bool CopyShortcut(string? editSelection = null) => Favorites.CopyShortcut(editSelection);

    /// <summary>
    /// Window activated (UI thread): refreshes the rates if stale, updates "synced N min ago" and re-reads
    /// the default pair (the v1 extension may have rewritten settings.json).
    /// </summary>
    public async Task OnActivatedAsync(CancellationToken ct = default)
    {
        if (_disposed) return;
        Sync.Update();
        DefaultPair?.Reload();
        await _board.RefreshIfStaleAsync(ct);
        if (_disposed) return;
        Sync.Update();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _board.StateChanged -= OnStateChanged;
        _resultAnnouncer.Dispose();
        Picker?.Dispose();
        DefaultPair?.Dispose();
        Chart?.Dispose();
        Settings?.Dispose();
        Favorites.Dispose();
        Sync.Dispose();
        CopyFeedback.Dispose();
    }

    private void OnStateChanged(object? sender, EventArgs e)
    {
        if (_disposed) return;
        var state = _board.State;
        Apply(state);
        Sync.Update();
        _resultAnnouncer.Observe(state);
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
