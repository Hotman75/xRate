using System.Globalization;
using xRate.Core.Charting;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Core.History;
using xRate.Presentation.Formatting;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>Compare chart (four slots, cache, last request wins, chips).</summary>
public sealed class ComparisonViewModelTests : IDisposable
{
    private static readonly CurrencyCode Eur = CurrencyCode.Parse("EUR");
    private static readonly DateOnly Today = new(2026, 11, 30);

    private readonly IDisposable _culture = UserCulture.Override(CultureInfo.GetCultureInfo("en-US"));
    private readonly StubHistoryService _history = new();
    private readonly FakeHistoryRangeService _ranges = new();
    private readonly ChartSeriesCache _cache = new();
    private readonly TimerTimeProvider _clock = new(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));

    public void Dispose() => _culture.Dispose();

    private ComparisonViewModel Create(IHistoryService? history = null)
    {
        var vm = new ComparisonViewModel(history ?? _history, _ranges, _cache, new ImmediateDispatcher(), () => _clock,
            ChartPadding.HistoryChart, EnglishAppTexts.Instance);
        vm.Resize(300, 140);
        return vm;
    }

    private Task LoadAsync(ComparisonViewModel vm, params string[] codes) =>
        vm.LoadAsync(Eur, codes, HistoryRange.Month, null, null, Today);

    [Fact]
    public void FourSlots_Always()
    {
        using var vm = Create();

        Assert.Equal(ComparisonViewModel.ComparisonSlotCount, vm.Slots.Count);
        Assert.Same(vm.Series1, vm.Slots[0]);
        Assert.Same(vm.Series4, vm.Slots[3]);
        Assert.Equal([1, 2, 3, 4], vm.Slots.Select(s => s.Slot));
        Assert.All(vm.Slots, s => Assert.False(s.IsActive));
        Assert.False(vm.HasData);
    }

    [Fact]
    public async Task Load_FetchesTheSeriesTogether_AndFillsTheSlots()
    {
        _history.Add("EUR", "USD", HistoryRange.Month, 1.0, 1.1);
        _history.Add("EUR", "GBP", HistoryRange.Month, 0.8, 0.84);
        using var vm = Create();

        await LoadAsync(vm, "USD", "GBP");

        Assert.Equal(["EUR/USD/Month", "EUR/GBP/Month"], _history.Calls);
        Assert.Equal(["USD", "GBP"], vm.Codes);
        Assert.Equal("USD", vm.Series1.Code);
        Assert.Equal("GBP", vm.Series2.Code);
        Assert.True(vm.Series2.IsActive);
        Assert.False(vm.Series3.IsActive);
        Assert.True(vm.HasData);
        Assert.False(vm.IsLoading);
        Assert.Equal(10.0, vm.Series1.Change!.Value, 6);
        Assert.Equal("+10.00%", vm.Series1.ChangeText);
        Assert.Equal("+5.00%", vm.Series2.ValueText);
        Assert.NotEmpty(vm.ValueLabels);
        Assert.Contains(vm.ValueLabels, l => l.IsZero);
        Assert.NotEmpty(vm.AccessibleSummary);
        Assert.Equal(2, _cache.Count);
    }

    [Fact]
    public async Task AtMostFourSeries()
    {
        using var vm = Create();

        await LoadAsync(vm, "USD", "GBP", "JPY", "CHF", "CAD");

        Assert.Equal(4, vm.Codes.Count);
        Assert.DoesNotContain("EUR/CAD/Month", _history.Calls);
    }

    [Fact]
    public async Task CachedSeries_ShownWithoutFetching()
    {
        _history.Add("EUR", "USD", HistoryRange.Month, 1.0, 1.1);
        _history.Add("EUR", "GBP", HistoryRange.Month, 0.8, 0.84);
        using var vm = Create();
        await LoadAsync(vm, "USD");
        _history.Calls.Clear();

        await LoadAsync(vm, "USD", "GBP");

        Assert.Equal(["EUR/GBP/Month"], _history.Calls);
    }

    [Fact]
    public async Task SameRequest_NothingFetched_UntilInvalidated()
    {
        _history.Add("EUR", "USD", HistoryRange.Month, 1.0, 1.1);
        using var vm = Create();
        await LoadAsync(vm, "USD");
        _cache.Clear();

        await LoadAsync(vm, "USD");
        Assert.Single(_history.Calls);

        vm.Invalidate();
        await LoadAsync(vm, "USD");
        Assert.Equal(2, _history.Calls.Count);
    }

    [Fact]
    public async Task LastRequestWins()
    {
        _history.Add("EUR", "USD", HistoryRange.Month, 1.0, 1.1);
        _history.Add("EUR", "GBP", HistoryRange.Month, 0.8, 0.84);
        _history.Add("EUR", "JPY", HistoryRange.Month, 160, 162);
        using var vm = Create();
        var gate = new TaskCompletionSource();
        _history.Gate = gate;

        var first = LoadAsync(vm, "USD", "GBP");
        var second = LoadAsync(vm, "USD", "JPY");
        Assert.True(vm.IsLoading);
        Assert.True(vm.Series2.IsLoading);
        gate.SetResult();
        await Task.WhenAll(first, second);

        Assert.Equal(["USD", "JPY"], vm.Codes);
        Assert.Equal("JPY", vm.Series2.Code);
        Assert.False(vm.Series2.IsLoading);
        Assert.False(vm.IsLoading);
    }

    [Fact]
    public async Task FirstLoad_ShowsTheSkeleton_After150Ms()
    {
        _history.Add("EUR", "USD", HistoryRange.Month, 1.0, 1.1);
        using var vm = Create();
        _history.Gate = new TaskCompletionSource();

        var load = LoadAsync(vm, "USD");
        Assert.False(vm.IsSkeletonVisible);
        _clock.Advance(TimeSpan.FromMilliseconds(150));
        Assert.True(vm.IsSkeletonVisible);
        Assert.False(vm.IsRefreshing);

        _history.Gate.SetResult();
        await load;
        Assert.False(vm.IsSkeletonVisible);
        Assert.False(vm.IsRefreshing);
    }

    [Fact]
    public async Task RangeChange_KeepsTheCurves_InTheRefreshState()
    {
        _history.Add("EUR", "USD", HistoryRange.Month, 1.0, 1.1);
        _history.Add("EUR", "USD", HistoryRange.Year, 1.0, 1.1, 1.2);
        using var vm = Create();
        await LoadAsync(vm, "USD");
        _history.Gate = new TaskCompletionSource();
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        var load = vm.LoadAsync(Eur, ["USD"], HistoryRange.Year, null, null, Today);
        _clock.Advance(TimeSpan.FromMilliseconds(150));

        Assert.True(vm.HasData);
        Assert.True(vm.IsRefreshing);
        Assert.False(vm.IsSkeletonVisible);
        Assert.Contains(nameof(ComparisonViewModel.IsRefreshing), changed);

        _history.Gate.SetResult();
        await load;
        Assert.False(vm.IsRefreshing);
    }

    [Fact]
    public async Task MissingSeries_FlaggedUnavailable()
    {
        _history.Add("EUR", "USD", HistoryRange.Month, 1.0, 1.1);
        using var vm = Create();

        await LoadAsync(vm, "USD", "XAU");

        Assert.True(vm.Series2.IsActive);
        Assert.True(vm.Series2.IsUnavailable);
        Assert.Equal("unavailable", vm.Series2.StatusText);
        Assert.Contains("unavailable", vm.Series2.AccessibleName, StringComparison.Ordinal);
        Assert.False(vm.Series1.IsUnavailable);
    }

    [Fact]
    public async Task UnexpectedFailure_AllUnavailable_FetchedAgainNextTime()
    {
        using var vm = Create();
        _history.Failure = new InvalidOperationException("boom");

        await LoadAsync(vm, "USD", "GBP");

        Assert.True(vm.Series1.IsUnavailable);
        Assert.True(vm.Series2.IsUnavailable);
        Assert.False(vm.IsLoading);

        _history.Failure = null;
        _history.Add("EUR", "USD", HistoryRange.Month, 1.0, 1.1);
        _history.Add("EUR", "GBP", HistoryRange.Month, 0.8, 0.84);
        await LoadAsync(vm, "USD", "GBP");
        Assert.False(vm.Series1.IsUnavailable);
        Assert.True(vm.HasData);
    }

    [Fact]
    public async Task StaleSeries_Flagged()
    {
        _history.Add("EUR", "USD", HistoryRange.Month, 1.0, 1.1);
        _history.AddStale("EUR", "GBP", HistoryRange.Month, 0.8, 0.84);
        using var vm = Create();

        await LoadAsync(vm, "USD", "GBP");

        Assert.False(vm.Series1.IsStale);
        Assert.True(vm.Series2.IsStale);
        Assert.True(vm.IsStale);
    }

    [Fact]
    public async Task LateSeries_ShowsItsStartDate()
    {
        var history = new PointsHistoryService();
        history.Add("USD", new DateOnly(2026, 10, 30), 1.0, 1.1, 1.2);
        history.Add("GBP", new DateOnly(2026, 11, 20), 0.8, 0.84);
        using var vm = Create(history);

        await LoadAsync(vm, "USD", "GBP");

        Assert.False(vm.Series1.StartsLate);
        Assert.True(vm.Series2.StartsLate);
        Assert.Equal(new DateOnly(2026, 11, 20), vm.Series2.FirstDate);
        Assert.Equal("from " + ChartTextFormatter.SeriesStart(new DateOnly(2026, 11, 20), CultureInfo.GetCultureInfo("en-US")),
            vm.Series2.StatusText);
    }

    [Fact]
    public async Task Reading_ShowsTheValueOfEachSeries()
    {
        _history.Add("EUR", "USD", HistoryRange.Month, 1.0, 1.1, 1.2);
        _history.Add("EUR", "GBP", HistoryRange.Month, 0.8, 0.84, 0.88);
        using var vm = Create();
        await LoadAsync(vm, "USD", "GBP");

        vm.HoverIndex(1);

        Assert.True(vm.HasHover);
        Assert.NotEmpty(vm.HoverText);
        Assert.Equal(1.1, vm.Series1.ReadingRate);
        Assert.Equal(10.0, vm.Series1.ReadingPercent!.Value, 6);
        Assert.Equal("+10.00%", vm.Series1.ValueText);
        Assert.Equal("+5.00%", vm.Series2.ValueText);

        vm.MoveHover(1);
        Assert.Equal(1.2, vm.Series1.ReadingRate);

        vm.ClearHover();
        Assert.False(vm.HasHover);
        Assert.Null(vm.Series1.ReadingRate);
        Assert.Equal(vm.Series1.ChangeText, vm.Series1.ValueText);
    }

    [Fact]
    public async Task Reading_SeriesWithoutValueAtThePoint_ShowsNothing_NotItsChangeOverTheWindow()
    {
        var history = new PointsHistoryService();
        history.Add("USD", new DateOnly(2026, 10, 30), 1.0, 1.1, 1.2);
        history.Add("GBP", new DateOnly(2026, 11, 20), 0.8, 0.84);
        using var vm = Create(history);
        await LoadAsync(vm, "USD", "GBP");
        Assert.NotEmpty(vm.Series2.ChangeText);

        vm.HoverIndex(0);

        Assert.True(vm.HasHover);
        Assert.Null(vm.Series2.ReadingPercent);
        Assert.Empty(vm.Series2.ValueText);
        Assert.Equal("GBP" + ChartTextFormatter.SummarySeparator + vm.Series2.StatusText, vm.Series2.AccessibleName);

        vm.ClearHover();
        Assert.Equal(vm.Series2.ChangeText, vm.Series2.ValueText);
    }

    [Fact]
    public async Task HasSeries_IndependentOfTheSize()
    {
        _history.Add("EUR", "USD", HistoryRange.Month, 1.0, 1.1);
        var vm = new ComparisonViewModel(_history, _ranges, _cache, new ImmediateDispatcher(), () => _clock,
            ChartPadding.HistoryChart, EnglishAppTexts.Instance);
        using (vm)
        {
            Assert.False(vm.HasSeries);

            await LoadAsync(vm, "USD", "GBP"); // not sized yet: no geometry, but a series to show

            Assert.True(vm.HasSeries);
            vm.Cancel();
            Assert.False(vm.HasSeries);
        }
    }

    [Fact]
    public async Task HasSeries_FalseWhenNoSeriesHasData()
    {
        using var vm = Create();

        await LoadAsync(vm, "USD", "GBP");

        Assert.False(vm.HasSeries);
    }

    [Fact]
    public async Task FreeWindow_GoesThroughTheRangeService()
    {
        _ranges.Add("EUR", "USD", HistoryDetail.Chart, 1.0, 1.1);
        _ranges.Add("EUR", "GBP", HistoryDetail.Chart, 0.8, 0.84);
        using var vm = Create();

        await vm.LoadAsync(Eur, ["USD", "GBP"], HistoryRange.Week, new DateOnly(2026, 11, 10), new DateOnly(2026, 11, 20), Today);

        Assert.Equal(["EUR/USD/2026-11-10/2026-11-20/Chart", "EUR/GBP/2026-11-10/2026-11-20/Chart"], _ranges.Calls);
        Assert.Empty(_history.Calls);
        Assert.True(vm.HasData);
    }

    [Fact]
    public async Task Cancel_EmptiesTheSlots()
    {
        _history.Add("EUR", "USD", HistoryRange.Month, 1.0, 1.1);
        using var vm = Create();
        await LoadAsync(vm, "USD", "GBP");

        vm.Cancel();

        Assert.All(vm.Slots, s => Assert.False(s.IsActive));
        Assert.False(vm.HasData);
        Assert.Empty(vm.Codes);
        Assert.Empty(vm.AccessibleSummary);
    }

    /// <summary>History where each series starts at a given date (series that starts later).</summary>
    private sealed class PointsHistoryService : IHistoryService
    {
        private readonly Dictionary<string, RateSeries> _series = new(StringComparer.OrdinalIgnoreCase);

        public void Add(string quote, DateOnly start, params double[] rates) =>
            _series[quote] = new RateSeries(Eur, CurrencyCode.Parse(quote),
                rates.Select((r, i) => new RatePoint(start.AddDays(i), r)).ToArray(), false);

        public Task<RateSeries?> GetSeriesAsync(CurrencyCode @base, CurrencyCode quote, HistoryRange range, CancellationToken ct) =>
            Task.FromResult(_series.TryGetValue(quote.Value, out var s) ? s : null);

        public Task<IReadOnlyDictionary<string, RateSeries>> GetSparklinesAsync(
            CurrencyCode @base, IReadOnlyCollection<CurrencyCode> quotes, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<string, RateSeries>>(new Dictionary<string, RateSeries>());

        public Task<IReadOnlyDictionary<string, RateSeries>> GetSeriesManyAsync(
            CurrencyCode @base, IReadOnlyCollection<CurrencyCode> quotes, HistoryRange range, CancellationToken ct)
        {
            var result = new Dictionary<string, RateSeries>(StringComparer.OrdinalIgnoreCase);
            foreach (var quote in quotes)
            {
                if (_series.TryGetValue(quote.Value, out var s)) result[quote.Value] = s;
            }
            return Task.FromResult<IReadOnlyDictionary<string, RateSeries>>(result);
        }
    }
}
