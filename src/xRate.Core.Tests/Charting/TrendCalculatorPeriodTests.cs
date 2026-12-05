using xRate.Core.Charting;
using xRate.Core.History;
using xRate.Core.Settings;

namespace xRate.Core.Tests.Charting;

/// <summary>Change over the "Trend period" setting (1 week, 1 month, 3 months, 1 year).</summary>
public class TrendCalculatorPeriodTests
{
    private const double Tolerance = 1e-9;
    private static readonly DateOnly Last = new(2026, 11, 30);

    /// <summary>One point per day over <paramref name="days"/> days ending on <see cref="Last"/>, rate = 1 + day index / 1000.</summary>
    private static RatePoint[] Daily(int days)
    {
        var points = new RatePoint[days];
        for (int i = 0; i < days; i++) points[i] = new RatePoint(Last.AddDays(i - days + 1), 1 + i / 1000.0);
        return points;
    }

    private static double RateOn(RatePoint[] points, DateOnly date) => points.Single(p => p.Date == date).Rate;

    [Fact]
    public void Week_SameAsComputeWeek()
    {
        var points = Daily(400);

        Assert.Equal(TrendCalculator.ComputeWeek(points), TrendCalculator.ComputeOver(points, TrendPeriod.Week));
    }

    [Theory]
    [InlineData(TrendPeriod.Month, 2026, 10, 30)]
    [InlineData(TrendPeriod.ThreeMonths, 2026, 8, 30)]
    [InlineData(TrendPeriod.Year, 2025, 11, 30)]
    public void Period_FromSameDayOfTheEarlierCalendarMonth(TrendPeriod period, int year, int month, int day)
    {
        var points = Daily(400);
        var from = new DateOnly(year, month, day);

        var trend = TrendCalculator.ComputeOver(points, period)!.Value;

        Assert.Equal(from, trend.From.Date);
        Assert.Equal(Last, trend.To.Date);
        double expected = (RateOn(points, Last) - RateOn(points, from)) / RateOn(points, from) * 100;
        Assert.Equal(expected, trend.ChangePercent, Tolerance);
        Assert.Equal(TrendDirection.Up, trend.Direction);
    }

    [Fact]
    public void Period_LongerThanSeries_UsesFirstPoint()
    {
        var points = Daily(20);

        var trend = TrendCalculator.ComputeOver(points, TrendPeriod.Year)!.Value;

        Assert.Equal(points[0], trend.From);
    }

    [Fact]
    public void Period_MissingLimitDay_UsesLatestEarlierPoint()
    {
        // No point on 30/10 (weekend gap): the change starts at the last rate published before.
        var points = Daily(60).Where(p => p.Date != new DateOnly(2026, 10, 30)).ToArray();

        var trend = TrendCalculator.ComputeOver(points, TrendPeriod.Month)!.Value;

        Assert.Equal(new DateOnly(2026, 10, 29), trend.From.Date);
    }

    [Fact]
    public void UndefinedPeriod_ActsAsOneWeek()
    {
        var points = Daily(60);

        Assert.Equal(TrendCalculator.ComputeWeek(points), TrendCalculator.ComputeOver(points, (TrendPeriod)42));
    }

    [Fact]
    public void FewerThanTwoPoints_ReturnsNull()
    {
        Assert.Null(TrendCalculator.ComputeOver([], TrendPeriod.Month));
        Assert.Null(TrendCalculator.ComputeOver([new RatePoint(Last, 1.1)], TrendPeriod.Year));
    }
}
