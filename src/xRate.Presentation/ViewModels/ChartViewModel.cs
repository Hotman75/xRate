using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Charting;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Core.History;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;
using xRate.Presentation.Formatting;
using xRate.Presentation.Text;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// History chart card: a single pair, source -> selected favorite (the first by default),
/// range 1W / 1M / 1Y / 5Y, geometry computed by Core Charting, reading on hover or by keyboard.
/// Hiding: <see cref="AppPreferences.ShowHistoryChart"/> (card absent) and
/// <see cref="AppPreferences.IsChartExpanded"/> (card collapsed); range remembered in <see cref="AppPreferences.ChartRange"/>.
/// The series is only requested when the card is displayed and expanded.
/// </summary>
public sealed partial class ChartViewModel : ObservableObject, IDisposable
{
    private readonly IBoardController _board;
    private readonly IHistoryService _history;
    private readonly IPreferencesService _preferences;
    private readonly Func<Action<AppPreferences>, Task> _updatePreferences;
    private readonly IUiDispatcher _dispatcher;
    private readonly ChartPadding _padding;
    private readonly IAppTexts _texts;

    private CancellationTokenSource? _loadCts;
    private int _loadVersion;
    private ChartLoadKey? _loadedKey;
    private readonly ChartSeriesCache _cache = new();
    private DelayedLoadingIndicator? _loadingIndicator;
    private double _width;
    private double _height;
    private bool _disposed;

    // Range of the displayed series (and its geometry): the texts follow it, not Range, which may get ahead of it
    // during a load. Updated with Series.
    private HistoryRange _seriesRange;

    /// <param name="board">Board: provides the source and the selected favorite.</param>
    /// <param name="history">History series (local cache).</param>
    /// <param name="preferences">Reads the preferences and notifies of changes.</param>
    /// <param name="updatePreferences">Only write point for the preferences (PreferencesUpdater.UpdateAsync on the app side).</param>
    /// <param name="dispatcher">UI thread (preference changes may arrive from elsewhere).</param>
    /// <param name="padding">Margins of the plot area; by default those of the validated prototype.</param>
    /// <param name="texts">Localized texts (accessible name, summary); by default the reference English.</param>
    /// <param name="comparison">Compare choices shared with the favorites list; null: session of its own for the card.</param>
    public ChartViewModel(
        IBoardController board,
        IHistoryService history,
        IPreferencesService preferences,
        Func<Action<AppPreferences>, Task> updatePreferences,
        IUiDispatcher dispatcher,
        ChartPadding? padding = null,
        IAppTexts? texts = null,
        ComparisonSession? comparison = null)
        : this(board, history, preferences, updatePreferences, dispatcher, null, null, null, false, padding, texts, null, comparison)
    {
    }

    /// <summary>
    /// Same card, with a free range ("Custom", From / To / Apply), Low / High / Avg statistics
    /// on the full series and CSV export (hidden in demo). Also zoom (announced to Narrator) and Compare mode.
    /// </summary>
    /// <param name="board">Board: provides the source and the selected favorite.</param>
    /// <param name="history">History series of the preset ranges (local cache).</param>
    /// <param name="preferences">Reads the preferences and notifies of changes.</param>
    /// <param name="updatePreferences">Only write point for the preferences.</param>
    /// <param name="dispatcher">Thread UI.</param>
    /// <param name="rangeService">Series of a free range and full series (statistics, CSV).</param>
    /// <param name="fileDialogs">CSV saving.</param>
    /// <param name="isDemo">Demo mode: CSV export unavailable.</param>
    /// <param name="time">Today (free range validation) and timer of "Saved".</param>
    /// <param name="padding">Margins of the plot area.</param>
    /// <param name="texts">Localized texts.</param>
    /// <param name="announcer">Narrator announcements of the zoom ("Showing ... to ..."); null: no announcement.</param>
    /// <param name="comparison">Compare mode choices shared with the favorites list; null: session of its own.</param>
    public ChartViewModel(
        IBoardController board,
        IHistoryService history,
        IPreferencesService preferences,
        Func<Action<AppPreferences>, Task> updatePreferences,
        IUiDispatcher dispatcher,
        IHistoryRangeService rangeService,
        IFileDialogs fileDialogs,
        bool isDemo,
        TimeProvider time,
        ChartPadding? padding = null,
        IAppTexts? texts = null,
        IAnnouncer? announcer = null,
        ComparisonSession? comparison = null)
        : this(
            board, history, preferences, updatePreferences, dispatcher,
            time ?? throw new ArgumentNullException(nameof(time)),
            rangeService ?? throw new ArgumentNullException(nameof(rangeService)),
            fileDialogs ?? throw new ArgumentNullException(nameof(fileDialogs)),
            isDemo,
            padding, texts, announcer, comparison)
    {
        InitCustomRangeDates();
    }

    // Common constructor: all services are set before the first state (pair, cache, Compare).
    private ChartViewModel(
        IBoardController board,
        IHistoryService history,
        IPreferencesService preferences,
        Func<Action<AppPreferences>, Task> updatePreferences,
        IUiDispatcher dispatcher,
        TimeProvider? time,
        IHistoryRangeService? rangeService,
        IFileDialogs? fileDialogs,
        bool isDemo,
        ChartPadding? padding,
        IAppTexts? texts,
        IAnnouncer? announcer,
        ComparisonSession? comparison)
    {
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(preferences);
        ArgumentNullException.ThrowIfNull(updatePreferences);
        ArgumentNullException.ThrowIfNull(dispatcher);
        _board = board;
        _history = history;
        _preferences = preferences;
        _updatePreferences = updatePreferences;
        _dispatcher = dispatcher;
        _padding = padding ?? ChartPadding.HistoryChart;
        _texts = texts ?? EnglishAppTexts.Instance;
        _rangeService = rangeService;
        _fileDialogs = fileDialogs;
        _isDemo = isDemo;
        if (time is not null) _time = time;
        _announcer = announcer;
        _comparison = comparison ?? new ComparisonSession(preferences, updatePreferences, dispatcher);
        Comparison = new ComparisonViewModel(
            history, rangeService, _cache, dispatcher, () => _time, _padding, _texts);

        PairText = string.Empty;
        RateText = AmountFormatter.Unknown;
        TrendText = string.Empty;
        AxisLabels = [];
        HoverText = string.Empty;
        AccessibleName = string.Empty;
        AccessibleSummary = string.Empty;

        Layout = ChartLayout.Empty(0, 0);
        ApplyPreferences(_preferences.Current);
        _seriesRange = Range;
        ApplyPair(_board.State);
        RefreshCompare();
        RefreshTexts();

        _board.StateChanged += OnBoardStateChanged;
        _preferences.Changed += OnPreferencesChanged;
        _comparison.Changed += OnComparisonChanged;
    }

    /// <summary>Ranges offered, in display order (1W, 1M, 3M, 1Y, 5Y, Max).</summary>
    public static IReadOnlyList<HistoryRange> Ranges => HistoryRangeLadder.Steps;

    /// <summary>Displayed range (remembered in the preferences).</summary>
    [ObservableProperty]
    public partial HistoryRange Range { get; private set; }

    /// <summary>"Show history chart" setting.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsVisible), nameof(IsContentVisible))]
    public partial bool IsChartEnabled { get; private set; }

    /// <summary>Card expanded (true) or collapsed.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsContentVisible))]
    public partial bool IsExpanded { get; private set; }

    /// <summary>Base currency of the pair (board source).</summary>
    [ObservableProperty]
    public partial CurrencyCode Base { get; private set; }

    /// <summary>Quote currency (selected favorite, otherwise the first one); null without a favorite.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsVisible), nameof(IsContentVisible))]
    public partial CurrencyCode? Quote { get; private set; }

    /// <summary>Displayed series; null while no data is available.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStale))]
    public partial RateSeries? Series { get; private set; }

    /// <summary>Geometry of the curve at the current size (empty without data or without a size).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasData), nameof(IsRefreshing), nameof(IsSkeletonVisible))]
    public partial ChartLayout Layout { get; private set; }

    /// <summary>Change over the range (chip with arrows); null with fewer than 2 points.</summary>
    [ObservableProperty]
    public partial Trend? Trend { get; private set; }

    /// <summary>Point read on hover or by keyboard; null outside a reading.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHover))]
    public partial ChartHit? Hover { get; private set; }

    /// <summary>Series loading in progress.</summary>
    [ObservableProperty]
    public partial bool IsLoading { get; private set; }

    /// <summary>
    /// Loading ring, shown only when <see cref="IsLoading"/> lasts more than 150 ms
    /// (a series served by the cache never makes it blink).
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRefreshing), nameof(IsSkeletonVisible))]
    public partial bool IsLoadingIndicatorVisible { get; private set; }

    // Texts (rate, axis, tooltip, accessibility): ChartViewModel.Texts.cs.

    /// <summary>Card present in the layout: setting on and at least one favorite.</summary>
    public bool IsVisible => IsChartEnabled && Quote is not null;

    /// <summary>Curve displayed: card present and expanded.</summary>
    public bool IsContentVisible => IsVisible && IsExpanded;

    /// <summary>There is a curve to draw.</summary>
    public bool HasData => !Layout.IsEmpty;

    /// <summary>
    /// A new series is loading (past 150 ms) while the previous curve is still drawn (range change):
    /// the card dims that curve and shows a thin progress bar.
    /// </summary>
    public bool IsRefreshing => IsLoadingIndicatorVisible && HasData;

    /// <summary>Loading (past 150 ms) with nothing drawn yet: the card shows a placeholder curve.</summary>
    public bool IsSkeletonVisible => IsLoadingIndicatorVisible && !HasData;

    /// <summary>Series served from a stale cache (refresh failed).</summary>
    public bool IsStale => Series?.IsStale ?? false;

    /// <summary>A reading (hover / keyboard) is in progress.</summary>
    public bool HasHover => Hover is not null;

    /// <summary>Loads the series if the card is displayed and the pair or range changed.</summary>
    public Task LoadAsync() => EnsureLoadedAsync();

    /// <summary>Reloads the series even if it is already loaded (after a rates refresh, for example).</summary>
    public Task ReloadAsync()
    {
        _cache.Clear();
        _loadedKey = null;
        Comparison.Invalidate();
        InvalidateChangeWindows();
        return EnsureLoadedAsync();
    }

    /// <summary>
    /// Forgets the series kept in memory (rates refreshed); the displayed curve stays until the
    /// next pair or range change, which requests the series again.
    /// </summary>
    public void InvalidateSeriesCache()
    {
        _cache.Clear();
        Comparison.Invalidate();
        InvalidateChangeWindows();
    }

    /// <summary>New size of the drawing surface (single chart and Compare chart): recomputes the geometry, the reading keeps its index.</summary>
    public void Resize(double width, double height)
    {
        // The Compare chart uses the same surface.
        Comparison.Resize(width, height);
        if (width == _width && height == _height) return;
        _width = width;
        _height = height;
        RebuildLayout(keepHoverIndex: true);
    }

    /// <summary>Pointer hover: point closest to <paramref name="x"/>.</summary>
    public void HoverAt(double x) => SetUserHover(ChartHitTester.Nearest(Layout, x));

    /// <summary>Reading of the point at index <paramref name="index"/> (clamped to the series).</summary>
    public void HoverIndex(int index) => SetUserHover(ChartHitTester.At(Layout, index));

    /// <summary>
    /// Left/right arrows: moves the reading by <paramref name="delta"/> points.
    /// With no reading in progress, starts at the last point.
    /// </summary>
    public void MoveHover(int delta) =>
        SetUserHover(Hover is { } hit
            ? ChartHitTester.At(Layout, hit.Index + delta)
            : ChartHitTester.At(Layout, Layout.Samples.Count - 1));

    /// <summary>End of the reading (pointer left, focus lost, Escape).</summary>
    public void ClearHover() => SetUserHover(null);

    /// <summary>Changes the range, remembers it and reloads the series.</summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task SelectRangeAsync(HistoryRange range)
    {
        // Choosing a preset range leaves the free range (even if it is the remembered range).
        if (range == Range && !IsCustomRange) return;
        ClearZoom(); // A segment clears the zoomed state.
        IsCustomRange = false;
        Range = range;
        var load = EnsureLoadedAsync();
        await WritePreferencesAsync(p => p.ChartRange = range);
        await load;
    }

    /// <summary>Collapses / expands the card and remembers the state.</summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task ToggleExpandedAsync()
    {
        bool expanded = !IsExpanded;
        IsExpanded = expanded;
        var load = EnsureLoadedAsync();
        await WritePreferencesAsync(p => p.IsChartExpanded = expanded);
        await load;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _board.StateChanged -= OnBoardStateChanged;
        _preferences.Changed -= OnPreferencesChanged;
        _comparison.Changed -= OnComparisonChanged;
        _loadCts?.Cancel();
        _loadCts?.Dispose();
        _loadCts = null;
        _loadingIndicator?.Dispose();
        Comparison.Dispose();
        DisposeStatistics();
    }

    private Task EnsureLoadedAsync()
    {
        if (_disposed || !IsContentVisible || Quote is not { } quote) return Task.CompletedTask;
        Task single = EnsureSeriesLoadedAsync(quote);
        // Compare mode: the single series stays loaded (header, return to the single chart), plus the compared series.
        return IsCompare ? Task.WhenAll(single, LoadComparisonAsync()) : single;
    }

    private async Task EnsureSeriesLoadedAsync(CurrencyCode quote)
    {
        ChartLoadKey key = CurrentKey(quote);
        if (_loadedKey == key)
        {
            // Back to the displayed series (range A -> B -> A) while B is loading: B is abandoned,
            // otherwise its series would show under range A.
            if (IsLoading)
            {
                _loadCts?.Cancel();
                _loadVersion++;
                IsLoading = false;
            }
            return;
        }

        // Pair or range already seen during the session: curve displayed immediately.
        if (_cache.TryGet(key, out RateSeries? cached))
        {
            ShowCachedSeries(key, cached);
            return;
        }

        _loadCts?.Cancel();
        _loadCts?.Dispose();
        var cts = new CancellationTokenSource();
        _loadCts = cts;
        int version = ++_loadVersion;
        IsLoading = true;

        try
        {
            RateSeries? series;
            bool cacheKey = true;
            try
            {
                series = await FetchChartSeriesAsync(key, cts.Token);
            }
            catch (OperationCanceledException) when (cts.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException or OperationCanceledException)
            {
                // The history service already serves the cache on failure: here, simply no data.
                series = null;
            }
            catch (Exception ex)
            {
                // Unexpected error (fire-and-forget call): no data, and the pair will be requested again.
                System.Diagnostics.Debug.WriteLine($"ChartViewModel: history unavailable: {ex.Message}");
                series = null;
                cacheKey = false;
            }

            if (_disposed || version != _loadVersion) return;
            if (cacheKey) _loadedKey = key;
            if (series is not null) _cache.Set(key, series);
            IsLoading = false;
            _seriesRange = key.Range;
            Series = series;
            RebuildLayout(keepHoverIndex: false);
            ShowStatistics(key, series, version);
        }
        finally
        {
            // Only the last request drives the indicator (a more recent one set it back to true).
            if (version == _loadVersion && IsLoading) IsLoading = false;
        }
    }

    /// <summary>Shows a series from the cache: any request in progress is abandoned (never the curve of another key).</summary>
    private void ShowCachedSeries(ChartLoadKey key, RateSeries series)
    {
        _loadCts?.Cancel();
        _loadCts?.Dispose();
        _loadCts = null;
        int version = ++_loadVersion;
        IsLoading = false;
        _loadedKey = key;
        _seriesRange = key.Range;
        Series = series;
        RebuildLayout(keepHoverIndex: false);
        ShowStatistics(key, series, version);
    }

    // Statistics hidden in Compare: nothing is requested (they come back when leaving the mode).
    private void ShowStatistics(ChartLoadKey key, RateSeries? series, int version)
    {
        if (IsCompare) ClearStatistics();
        else StartStatistics(key, series, version);
    }

    partial void OnIsLoadingChanged(bool value)
    {
        // _dispatcher is null while the generated properties are initialized.
        if (_dispatcher is null) return;
        _loadingIndicator ??= new DelayedLoadingIndicator(() => _time, _dispatcher, visible => IsLoadingIndicatorVisible = visible);
        if (value) _loadingIndicator.Start();
        else _loadingIndicator.Stop();
    }

    private void RebuildLayout(bool keepHoverIndex)
    {
        var series = Series;
        Layout = series is null
            ? ChartLayout.Empty(_width, _height)
            : ChartGeometry.Build(series.Points, _width, _height, _padding);
        Trend = series is null ? null : TrendCalculator.Compute(series.Points);
        Hover = keepHoverIndex && Hover is { } hit ? ChartHitTester.At(Layout, hit.Index) : null;
        RefreshTexts();
    }

    private void OnBoardStateChanged(object? sender, EventArgs e)
    {
        bool pairChanged = ApplyPair(_board.State);
        // Compare: displayed currencies added, removed or reordered (favorites and temporaries): curves to review.
        bool compareChanged = RefreshCompare();
        if (pairChanged || compareChanged) _ = EnsureLoadedAsync();
        if (!pairChanged) RefreshRateTexts(); // Same pair (typing, new rates): only the current rate may have changed.
    }

    private void OnPreferencesChanged(object? sender, EventArgs e)
    {
        if (_dispatcher.HasThreadAccess) ApplyPreferencesAndLoad();
        else _dispatcher.Post(ApplyPreferencesAndLoad);
    }

    private void ApplyPreferencesAndLoad()
    {
        if (_disposed) return;
        ApplyPreferences(_preferences.Current);
        RefreshCompare();
        _ = EnsureLoadedAsync();
    }

    private void ApplyPreferences(AppPreferences p)
    {
        IsChartEnabled = p.ShowHistoryChart;
        IsExpanded = p.IsChartExpanded;
        Range = Enum.IsDefined(p.ChartRange) ? p.ChartRange : HistoryRange.Month;
    }

    /// <summary>Updates the pair from the board; true if it changed (the old curve is then cleared).</summary>
    private bool ApplyPair(BoardState state)
    {
        CurrencyCode? quote = BoardTarget.CodeOf(state);
        if (state.Source == Base && quote == Quote) return false;

        Base = state.Source;
        Quote = quote;

        // Pair already seen: its curve is displayed right away (without going through the empty state).
        if (quote is { } q && IsContentVisible && _cache.TryGet(CurrentKey(q), out RateSeries? cached))
        {
            ShowCachedSeries(CurrentKey(q), cached);
            return true;
        }

        // A curve of another pair would be misleading: it is cleared until the next load.
        _loadCts?.Cancel();
        _loadVersion++;
        _loadedKey = null;
        IsLoading = false;
        _seriesRange = Range;
        Series = null;
        RebuildLayout(keepHoverIndex: false);
        ClearStatistics();
        return true;
    }

    private async Task WritePreferencesAsync(Action<AppPreferences> mutate)
    {
        try
        {
            await _updatePreferences(mutate);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Preference not remembered: the current display stays valid for the session.
        }
    }
}
