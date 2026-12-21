using CommunityToolkit.Mvvm.ComponentModel;
using xRate.Core.Charting;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Core.History;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Compare chart of the chart card: up to four pairs of the source, each in percent from its first point
/// in the window (<see cref="SeriesNormalizer"/>), drawn by <see cref="MultiChartGeometry"/>. Four slots always
/// instantiated (<see cref="Series1"/> to <see cref="Series4"/>, <see cref="Slots"/>), inactive when fewer series are
/// compared. Series already seen come from the shared session cache at once; the missing ones are fetched together
/// ("last wins": a later request discards an earlier one). Offline: series of the cache, missing series absent and
/// flagged "unavailable". Reading: vertical line, one point per series, date in the bubble, values in the chips.
/// Driven by <see cref="ChartViewModel"/> (range, free range and zoom of the card). UI thread only.
/// </summary>
public sealed partial class ComparisonViewModel : ObservableObject, IDisposable
{
    private readonly IHistoryService _history;
    private readonly IHistoryRangeService? _rangeService;
    private readonly ChartSeriesCache _cache;
    private readonly ChartPadding _padding;
    private readonly IAppTexts _texts;
    private readonly ComparisonSeriesViewModel[] _slots;
    private readonly RateSeries?[] _series = new RateSeries?[ComparisonSlotCount];
    private readonly DelayedLoadingIndicator _loadingIndicator;

    private CancellationTokenSource? _loadCts;
    private int _loadVersion;
    private ComparisonRequest? _request;
    private DateOnly _windowFrom;
    private HistoryRange _textRange = HistoryRange.Month;
    private double _width;
    private double _height;
    private bool _disposed;

    /// <summary>Number of slots (at most four active curves, <see cref="Core.Settings.ComparisonSelection.MaxSeries"/>).</summary>
    public const int ComparisonSlotCount = 4;

    internal ComparisonViewModel(
        IHistoryService history,
        IHistoryRangeService? rangeService,
        ChartSeriesCache cache,
        IUiDispatcher dispatcher,
        Func<TimeProvider> time,
        ChartPadding padding,
        IAppTexts texts)
    {
        _history = history ?? throw new ArgumentNullException(nameof(history));
        _rangeService = rangeService;
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        _padding = padding;
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));

        _slots = new ComparisonSeriesViewModel[ComparisonSlotCount];
        for (int i = 0; i < _slots.Length; i++) _slots[i] = new ComparisonSeriesViewModel(i, texts);
        Slots = _slots;
        _loadingIndicator = new DelayedLoadingIndicator(time, dispatcher, visible => IsLoadingIndicatorVisible = visible);

        Layout = MultiChartLayout.Empty(0, 0, ComparisonSlotCount);
        AxisLabels = [];
        ValueLabels = [];
    }

    /// <summary>Slot 1: first active curve in list order (brand blue).</summary>
    public ComparisonSeriesViewModel Series1 => _slots[0];

    /// <summary>Slot 2.</summary>
    public ComparisonSeriesViewModel Series2 => _slots[1];

    /// <summary>Slot 3.</summary>
    public ComparisonSeriesViewModel Series3 => _slots[2];

    /// <summary>Slot 4.</summary>
    public ComparisonSeriesViewModel Series4 => _slots[3];

    /// <summary>The four slots, in order (chips: show the active ones).</summary>
    public IReadOnlyList<ComparisonSeriesViewModel> Slots { get; }

    /// <summary>Geometry at the current size: one entry per slot (empty when unused or without data).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasData), nameof(IsRefreshing), nameof(IsSkeletonVisible))]
    public partial MultiChartLayout Layout { get; private set; }

    /// <summary>Point read (pointer or keyboard); null outside reading.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHover))]
    public partial MultiChartHit? Hover { get; private set; }

    /// <summary>Date of the point read, for the bubble; empty outside reading.</summary>
    [ObservableProperty]
    public partial string HoverText { get; private set; } = string.Empty;

    /// <summary>Labels of the date axis.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<ChartAxisLabel> AxisLabels { get; private set; }

    /// <summary>Labels of the percent axis ("+2%", "0%"), the 0 line flagged.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<ChartValueLabel> ValueLabels { get; private set; }

    /// <summary>Missing series are being fetched.</summary>
    [ObservableProperty]
    public partial bool IsLoading { get; private set; }

    /// <summary>Loading ring: shown only when <see cref="IsLoading"/> lasts more than 150 ms.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRefreshing), nameof(IsSkeletonVisible))]
    public partial bool IsLoadingIndicatorVisible { get; private set; }

    /// <summary>At least one series shown comes from a stale cache.</summary>
    [ObservableProperty]
    public partial bool IsStale { get; private set; }

    /// <summary>Accessible summary of the chart: chips of the active series ("USD, +1.20%; GBP, unavailable").</summary>
    [ObservableProperty]
    public partial string AccessibleSummary { get; private set; } = string.Empty;

    /// <summary>
    /// At least one series has valid points in the window, whatever the size of the drawing surface (empty state
    /// "History unavailable" of the Compare chart).
    /// </summary>
    [ObservableProperty]
    public partial bool HasSeries { get; private set; }

    /// <summary>There are strokes to draw.</summary>
    public bool HasData => !Layout.IsEmpty;

    /// <summary>
    /// A new series is loading (past 150 ms) while the previous curve is still drawn (range change):
    /// the card dims that curve and shows a thin progress bar.
    /// </summary>
    public bool IsRefreshing => IsLoadingIndicatorVisible && HasData;

    /// <summary>Loading (past 150 ms) with nothing drawn yet: the card shows a placeholder curve.</summary>
    public bool IsSkeletonVisible => IsLoadingIndicatorVisible && !HasData;

    /// <summary>A reading is in progress.</summary>
    public bool HasHover => Hover is not null;

    /// <summary>Codes of the active slots, in order.</summary>
    public IReadOnlyList<string> Codes => _request?.Codes ?? [];

    /// <summary>New size of the drawing surface: geometry rebuilt, the reading keeps its column.</summary>
    public void Resize(double width, double height)
    {
        if (width == _width && height == _height) return;
        _width = width;
        _height = height;
        Rebuild(keepHoverIndex: true);
    }

    /// <summary>Pointer reading: column nearest to <paramref name="x"/>.</summary>
    public void HoverAt(double x) => Hover = MultiChartHitTester.Nearest(Layout, x);

    /// <summary>Reading of column <paramref name="index"/> (clamped).</summary>
    public void HoverIndex(int index) => Hover = MultiChartHitTester.At(Layout, index);

    /// <summary>Left / right arrows: moves the reading by <paramref name="delta"/> columns; starts at the last one.</summary>
    public void MoveHover(int delta) =>
        Hover = Hover is { } hit
            ? MultiChartHitTester.At(Layout, hit.ColumnIndex + delta)
            : MultiChartHitTester.At(Layout, Layout.Columns.Count - 1);

    /// <summary>End of the reading (pointer left, focus lost, Esc).</summary>
    public void ClearHover() => Hover = null;

    /// <summary>
    /// Shows <paramref name="codes"/> (active curves in list order, at most four) for <paramref name="base"/> over the preset
    /// <paramref name="range"/>, or over <paramref name="from"/> – <paramref name="to"/> when both are given (free range or
    /// zoom; <paramref name="range"/> then gives the date formats). Same request as the one shown: nothing fetched.
    /// </summary>
    internal async Task LoadAsync(CurrencyCode @base, IReadOnlyList<string> codes, HistoryRange range, DateOnly? from, DateOnly? to, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(codes);
        if (_disposed) return;

        bool isCustom = from is not null && to is not null && _rangeService is not null;
        var request = new ComparisonRequest(@base, Take(codes), range, isCustom ? from : null, isCustom ? to : null);
        if (_request is { } current && current.Equals(request)) return;

        _loadCts?.Cancel();
        _loadCts?.Dispose();
        _loadCts = null;
        int version = ++_loadVersion;
        bool sameCurves = _request is { } shown && shown.Base == request.Base
            && shown.Codes.AsSpan().SequenceEqual(request.Codes, StringComparer.OrdinalIgnoreCase);
        _request = request;
        DateOnly windowFrom = request.From ?? range.From(today);
        var next = new RateSeries?[ComparisonSlotCount];

        // Series already seen: shown at once; the others are fetched together.
        var missing = new List<CurrencyCode>(request.Codes.Length);
        var unavailable = new bool[ComparisonSlotCount];
        for (int i = 0; i < request.Codes.Length; i++)
        {
            if (!CurrencyCode.TryParse(request.Codes[i], out CurrencyCode quote) || quote == @base)
            {
                unavailable[i] = true;
                continue;
            }
            if (_cache.TryGet(request.KeyOf(quote), out RateSeries? cached)) next[i] = cached;
            else missing.Add(quote);
        }

        // Same curves over another period: the shown ones stay (dimmed by the view) until the new ones arrive.
        bool keepShown = sameCurves && missing.Count > 0 && HasData;
        if (!keepShown)
        {
            Commit(next, windowFrom, range);
            ApplySlots(request, missing, unavailable);
            Rebuild(keepHoverIndex: false);
        }
        if (missing.Count == 0)
        {
            IsLoading = false;
            return;
        }

        var cts = new CancellationTokenSource();
        _loadCts = cts;
        IsLoading = true;
        IReadOnlyDictionary<string, RateSeries> fetched;
        bool failed = false;
        try
        {
            fetched = request is { From: { } f, To: { } t }
                ? await _rangeService!.GetManyAsync(@base, missing, f, t, HistoryDetail.Chart, cts.Token)
                : await _history.GetSeriesManyAsync(@base, missing, range, cts.Token);
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            return;
        }
#pragma warning disable CA1031 // Fire-and-forget call: missing series are flagged unavailable, never an exception.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"ComparisonViewModel: series unavailable: {ex.Message}");
            fetched = new Dictionary<string, RateSeries>();
            failed = true;
        }

        if (_disposed || version != _loadVersion) return;
        for (int i = 0; i < request.Codes.Length; i++)
        {
            if (next[i] is not null || unavailable[i] || !CurrencyCode.TryParse(request.Codes[i], out CurrencyCode quote)) continue;
            if (TryFind(fetched, quote.Value, out RateSeries? series) && series.Base == @base && series.Quote == quote)
            {
                next[i] = series;
                _cache.Set(request.KeyOf(quote), series);
            }
            else
            {
                unavailable[i] = true;
            }
        }

        // Unexpected failure: the same request will be fetched again next time.
        if (failed) _request = null;
        IsLoading = false;
        Commit(next, windowFrom, range);
        ApplySlots(request, [], unavailable);
        Rebuild(keepHoverIndex: false);
    }

    private void Commit(RateSeries?[] series, DateOnly windowFrom, HistoryRange textRange)
    {
        Array.Copy(series, _series, ComparisonSlotCount);
        _windowFrom = windowFrom;
        _textRange = textRange;
    }

    /// <summary>Next load fetches again (cache cleared, rates refreshed); what is shown stays.</summary>
    internal void Invalidate() => _request = null;

    /// <summary>Compare mode left: pending load abandoned, slots emptied.</summary>
    internal void Cancel()
    {
        _loadCts?.Cancel();
        _loadVersion++;
        _request = null;
        IsLoading = false;
        Array.Clear(_series);
        HasSeries = false;
        foreach (var slot in _slots) slot.Clear();
        Hover = null;
        Layout = MultiChartLayout.Empty(_width, _height, ComparisonSlotCount);
        AxisLabels = [];
        ValueLabels = [];
        IsStale = false;
        AccessibleSummary = string.Empty;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _loadCts?.Cancel();
        _loadCts?.Dispose();
        _loadCts = null;
        _loadingIndicator.Dispose();
    }

    private void ApplySlots(ComparisonRequest request, List<CurrencyCode> missing, bool[] unavailable)
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            if (i >= request.Codes.Length)
            {
                _slots[i].Clear();
                continue;
            }
            bool loading = !unavailable[i] && _series[i] is null && missing.Exists(q => string.Equals(q.Value, request.Codes[i], StringComparison.OrdinalIgnoreCase));
            _slots[i].Assign(request.Codes[i], loading, unavailable[i], _series[i]?.IsStale ?? false);
        }
    }

    private void Rebuild(bool keepHoverIndex)
    {
        int count = _request?.Codes.Length ?? 0;
        var normalized = new IReadOnlyList<NormalizedPoint>[count];
        bool hasSeries = false;
        for (int i = 0; i < count; i++)
        {
            normalized[i] = _series[i] is { } series ? SeriesNormalizer.Normalize(series.Points, _windowFrom) : [];
            hasSeries |= normalized[i].Count > 0;
        }
        HasSeries = hasSeries;

        Layout = count == 0
            ? MultiChartLayout.Empty(_width, _height, ComparisonSlotCount)
            : MultiChartGeometry.Build(normalized, _width, _height, _padding);
        for (int i = 0; i < _slots.Length; i++)
        {
            if (i < Layout.Series.Count && i < count) _slots[i].ApplyGeometry(Layout.Series[i]);
            else if (i >= count) _slots[i].ApplyGeometry(MultiChartSeries.Empty(i));
        }

        var culture = UserCulture.Current;
        AxisLabels = ChartTextFormatter.AxisLabels(Layout.DateTicks, _textRange, culture);
        ValueLabels = ChartTextFormatter.PercentLabels(Layout.ValueTicks, Layout.ValueTickDecimals, culture);
        IsStale = Array.Exists(_series, s => s?.IsStale ?? false);

        MultiChartHit? previous = Hover;
        Hover = keepHoverIndex && previous is { } hit ? MultiChartHitTester.At(Layout, hit.ColumnIndex) : null;
        if (previous is null && Hover is null) RefreshSummary();
    }

    partial void OnHoverChanged(MultiChartHit? value)
    {
        // _slots is null while the generated properties are initialized.
        if (_slots is null) return;
        for (int i = 0; i < _slots.Length; i++)
        {
            MultiChartSample? reading = value is not null && i < value.Readings.Count ? value.Readings[i] : null;
            _slots[i].ApplyReading(reading, value is not null);
        }
        HoverText = value is null ? string.Empty : ChartTextFormatter.HoverDate(value.Date, _textRange, UserCulture.Current);
        RefreshSummary();
    }

    partial void OnIsLoadingChanged(bool value)
    {
        if (_loadingIndicator is null) return;
        if (value) _loadingIndicator.Start();
        else _loadingIndicator.Stop();
    }

    private void RefreshSummary()
    {
        var parts = new List<string>(ComparisonSlotCount);
        foreach (var slot in _slots)
        {
            if (slot.IsActive && slot.AccessibleName.Length > 0) parts.Add(slot.AccessibleName);
        }
        AccessibleSummary = string.Join("; ", parts);
    }

    private static string[] Take(IReadOnlyList<string> codes)
    {
        int count = Math.Min(codes.Count, ComparisonSlotCount);
        var result = new string[count];
        for (int i = 0; i < count; i++) result[i] = codes[i].ToUpperInvariant();
        return result;
    }

    private static bool TryFind(IReadOnlyDictionary<string, RateSeries> fetched, string code, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out RateSeries? series)
    {
        if (fetched.TryGetValue(code, out series)) return true;
        foreach (var (key, value) in fetched)
        {
            if (string.Equals(key, code, StringComparison.OrdinalIgnoreCase))
            {
                series = value;
                return true;
            }
        }
        series = null;
        return false;
    }

    /// <summary>Series asked for: pair codes, preset range or free window.</summary>
    private sealed record ComparisonRequest(CurrencyCode Base, string[] Codes, HistoryRange Range, DateOnly? From, DateOnly? To)
    {
        public ChartLoadKey KeyOf(CurrencyCode quote) => new(Base, quote, Range, From, To);

        public bool Equals(ComparisonRequest? other) =>
            other is not null && Base == other.Base && Range == other.Range && From == other.From && To == other.To
            && Codes.AsSpan().SequenceEqual(other.Codes);

        public override int GetHashCode() => HashCode.Combine(Base, Range, From, To, Codes.Length);
    }
}
