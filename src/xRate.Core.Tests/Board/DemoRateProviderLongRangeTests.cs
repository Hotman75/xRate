using xRate.Core.History;
using xRate.Core.Parsing;
using xRate.Core.Rates;
using static xRate.Core.Tests.Board.BoardTestData;

namespace xRate.Core.Tests.Board;

/// <summary>Deterministic demo series for 3M and Max (since 1999), without a grouped request.</summary>
public class DemoRateProviderLongRangeTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private static readonly DateOnly To = DemoRateProvider.RatesDate;

    [Fact]
    public async Task Max_MonthlyFromMinDate_DeterministicPositiveAndBounded()
    {
        var a = (await new DemoRateProvider().GetSeriesAsync(Eur, Usd, QueryDateParser.MinDate, To, SeriesGrouping.Month, Ct))!;
        var b = (await new DemoRateProvider().GetSeriesAsync(Eur, Usd, QueryDateParser.MinDate, To, SeriesGrouping.Month, Ct))!;

        Assert.Equal(a.Points, b.Points);
        Assert.Equal(QueryDateParser.MinDate, a.Points[0].Date);
        Assert.InRange(a.Points.Count, 330, 340);
        Assert.Equal(a.Points.OrderBy(p => p.Date), a.Points);
        double latest = a.Points[^1].Rate;
        Assert.All(a.Points, p =>
        {
            Assert.True(double.IsFinite(p.Rate) && p.Rate > 0, $"{p.Date}: {p.Rate}");
            Assert.InRange(p.Rate / latest, 0.2, 5); // damped trend: no drift over 28 years
        });
    }

    [Fact]
    public async Task FromBeforeMinDate_IsClampedToMinDate()
    {
        var series = (await new DemoRateProvider().GetSeriesAsync(Eur, Usd, new DateOnly(1990, 1, 1), To, SeriesGrouping.Month, Ct))!;

        Assert.Equal(QueryDateParser.MinDate, series.Points[0].Date);
    }

    [Fact]
    public async Task ThreeMonths_DailyEndsOnFrozenDate_Deterministic()
    {
        var from = To.AddMonths(-3);
        var a = (await new DemoRateProvider().GetSeriesAsync(Eur, Usd, from, To, SeriesGrouping.Day, Ct))!;
        var b = (await new DemoRateProvider().GetSeriesAsync(Eur, Usd, from, To, SeriesGrouping.Day, Ct))!;

        Assert.Equal(a.Points, b.Points);
        Assert.Equal(To, a.Points[^1].Date);
        Assert.True(a.Points.Count > 60);
    }

    [Fact]
    public void Demo_DoesNotImplementGroupedRequests()
    {
        IRateProvider demo = new DemoRateProvider();
        Assert.False(demo is IMultiSeriesProvider);
    }
}
