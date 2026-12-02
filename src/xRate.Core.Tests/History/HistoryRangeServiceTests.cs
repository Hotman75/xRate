using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Rates;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.History;

/// <summary>Phase 7b, T6 : plage libre (pas jour / semaine / mois, Chart échantillonné, Full complet).</summary>
public class HistoryRangeServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 1);
    private static readonly CurrencyCode Eur = CurrencyCode.Parse("EUR");
    private static readonly CurrencyCode Usd = CurrencyCode.Parse("USD");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly FakeSeriesProvider _provider = new();
    private readonly HistoryRangeService _service;

    public HistoryRangeServiceTests() => _service = new HistoryRangeService(_provider, new ManualTimeProvider(Now));

    private static IEnumerable<RatePoint> Daily(DateOnly from, int count) =>
        Enumerable.Range(0, count).Select(i => new RatePoint(from.AddDays(i), 1 + i % 17 * 0.01));

    [Theory]
    [InlineData("2024-01-01", "2024-12-31", SeriesGrouping.Day)]   // 365 days
    [InlineData("2024-01-01", "2025-01-01", SeriesGrouping.Day)]   // 366 days
    [InlineData("2024-01-01", "2025-01-02", SeriesGrouping.Week)]  // 367 days
    [InlineData("2020-01-01", "2025-01-01", SeriesGrouping.Week)]  // 5 years
    [InlineData("2020-01-01", "2025-01-02", SeriesGrouping.Month)]
    public void GroupingFor_Thresholds(string from, string to, SeriesGrouping expected) =>
        Assert.Equal(expected, HistoryRangeService.GroupingFor(
            DateOnly.ParseExact(from, "yyyy-MM-dd"), DateOnly.ParseExact(to, "yyyy-MM-dd")));

    [Fact]
    public async Task ShortRange_IsComplete_InBothDetails()
    {
        var from = new DateOnly(2024, 1, 1);
        _provider.SetData("USD", SeriesGrouping.Day, Daily(from, 31));

        var chart = await _service.GetRangeAsync(Eur, Usd, from, from.AddDays(30), HistoryDetail.Chart, Ct);
        var full = await _service.GetRangeAsync(Eur, Usd, from, from.AddDays(30), HistoryDetail.Full, Ct);

        Assert.Equal(31, chart?.Points.Count);
        Assert.Equal(31, full?.Points.Count);
        Assert.Single(_provider.Calls); // full series cached
    }

    [Fact]
    public async Task LongDailyRange_ChartIsDownsampled_FullIsComplete()
    {
        var from = new DateOnly(2024, 1, 1);
        var to = from.AddDays(300);
        _provider.SetData("USD", SeriesGrouping.Day, Daily(from, 301));

        var chart = await _service.GetRangeAsync(Eur, Usd, from, to, HistoryDetail.Chart, Ct);
        var full = await _service.GetRangeAsync(Eur, Usd, from, to, HistoryDetail.Full, Ct);

        Assert.NotNull(chart);
        Assert.Equal(HistoryRangeService.MaxChartPoints, chart.Points.Count);
        Assert.Equal(from, chart.Points[0].Date);
        Assert.Equal(to, chart.Points[^1].Date);
        Assert.Equal(301, full?.Points.Count);
        Assert.Equal(SeriesGrouping.Day, Assert.Single(_provider.Calls).Grouping);
    }

    [Fact]
    public async Task LongRange_UsesMonthlyStep()
    {
        var from = new DateOnly(2010, 1, 1);
        var to = new DateOnly(2020, 1, 1);
        _provider.SetData("USD", SeriesGrouping.Month,
            Enumerable.Range(0, 121).Select(i => new RatePoint(from.AddMonths(i), 1.1)));

        var full = await _service.GetRangeAsync(Eur, Usd, from, to, HistoryDetail.Full, Ct);

        Assert.Equal(121, full?.Points.Count);
        Assert.Equal(SeriesGrouping.Month, Assert.Single(_provider.Calls).Grouping);
    }

    [Fact]
    public async Task CarryPoint_PrecedesARangeStartingOnAWeekend()
    {
        _provider.SetData("USD", SeriesGrouping.Day,
        [
            new RatePoint(new DateOnly(2024, 3, 1), 1.08),
            new RatePoint(new DateOnly(2024, 3, 4), 1.09),
            new RatePoint(new DateOnly(2024, 3, 5), 1.10),
        ]);

        var full = await _service.GetRangeAsync(Eur, Usd, new DateOnly(2024, 3, 2), new DateOnly(2024, 3, 5), HistoryDetail.Full, Ct);

        Assert.NotNull(full);
        Assert.Equal([new DateOnly(2024, 3, 1), new DateOnly(2024, 3, 4), new DateOnly(2024, 3, 5)], full.Points.Select(p => p.Date));
    }

    [Theory]
    [InlineData("2024-03-01", "2024-03-01")]   // from == to
    [InlineData("2024-03-05", "2024-03-01")]   // from > to
    [InlineData("1999-01-03", "2000-01-01")]   // before Jan 4, 1999
    [InlineData("2026-11-01", "2026-12-02")]   // after today
    public async Task InvalidRange_GivesNull_WithoutCall(string from, string to)
    {
        Assert.Null(await _service.GetRangeAsync(Eur, Usd,
            DateOnly.ParseExact(from, "yyyy-MM-dd"), DateOnly.ParseExact(to, "yyyy-MM-dd"), HistoryDetail.Full, Ct));
        Assert.Empty(_provider.Calls);
    }

    [Fact]
    public async Task InvalidPairOrDetail_GivesNull()
    {
        var from = new DateOnly(2024, 1, 1);
        Assert.Null(await _service.GetRangeAsync(Eur, Eur, from, Today, HistoryDetail.Full, Ct));
        Assert.Null(await _service.GetRangeAsync(default, Usd, from, Today, HistoryDetail.Full, Ct));
        Assert.Null(await _service.GetRangeAsync(Eur, Usd, from, Today, (HistoryDetail)9, Ct));
        Assert.Empty(_provider.Calls);
    }

    [Fact]
    public async Task OfflineOrThrowingOrEmpty_GivesNull_NothingCached()
    {
        var from = new DateOnly(2024, 1, 1);
        var to = new DateOnly(2024, 2, 1);

        _provider.Offline = true;
        Assert.Null(await _service.GetRangeAsync(Eur, Usd, from, to, HistoryDetail.Full, Ct));
        _provider.Offline = false;
        Assert.Null(await _service.GetRangeAsync(Eur, Usd, from, to, HistoryDetail.Full, Ct)); // no data
        _provider.Throws = true;
        Assert.Null(await _service.GetRangeAsync(Eur, Usd, from, to, HistoryDetail.Full, Ct));
        Assert.Equal(3, _provider.Calls.Count);
    }

    [Fact]
    public void Slice_KeepsTheRangeAndTheCarryPoint()
    {
        var points = new List<RatePoint>
        {
            new(new DateOnly(2024, 1, 1), 1), new(new DateOnly(2024, 1, 5), 2),
            new(new DateOnly(2024, 1, 10), 3), new(new DateOnly(2024, 1, 20), 4),
        };

        Assert.Equal([2.0, 3.0], HistoryRangeService.Slice(points, new DateOnly(2024, 1, 5), new DateOnly(2024, 1, 15)).Select(p => p.Rate));
        Assert.Equal([2.0, 3.0], HistoryRangeService.Slice(points, new DateOnly(2024, 1, 7), new DateOnly(2024, 1, 15)).Select(p => p.Rate));
        Assert.Equal([3.0], HistoryRangeService.Slice(points, new DateOnly(2024, 1, 11), new DateOnly(2024, 1, 15)).Select(p => p.Rate));
    }
}
