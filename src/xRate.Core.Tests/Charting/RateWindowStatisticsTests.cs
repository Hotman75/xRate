using xRate.Core.Charting;
using xRate.Core.History;

namespace xRate.Core.Tests.Charting;

public class RateWindowStatisticsTests
{
    private static readonly DateOnly Last = new(2026, 12, 4);

    private static RatePoint P(int daysBefore, double rate) => new(Last.AddDays(-daysBefore), rate);

    [Fact]
    public void Of_WeekWindow_LowHighAndChangeOfTheLastSevenDays()
    {
        RatePoint[] points = [P(30, 0.90), P(10, 1.20), P(7, 1.00), P(3, 0.95), P(1, 1.10), P(0, 1.05)];

        var week = RateWindowStatistics.Of(points, 7)!;

        Assert.Equal(7, week.Days);
        Assert.Equal(0.95, week.Low);
        Assert.Equal(1.10, week.High);
        Assert.NotNull(week.Change);
        Assert.Equal(5.0, week.Change!.Value.ChangePercent, 6);
        Assert.Equal(TrendDirection.Up, week.Change.Value.Direction);
    }

    [Fact]
    public void Of_MonthWindow_IncludesOlderPoints()
    {
        RatePoint[] points = [P(30, 0.90), P(10, 1.20), P(0, 0.99)];

        var month = RateWindowStatistics.Of(points, 30)!;

        Assert.Equal(0.90, month.Low);
        Assert.Equal(1.20, month.High);
        Assert.Equal(10.0, month.Change!.Value.ChangePercent, 6);
    }

    [Fact]
    public void Of_InvalidPointsIgnored_SinglePointHasNoChange()
    {
        RatePoint[] points = [P(2, double.NaN), P(1, -1), P(0, 1.5)];

        var stats = RateWindowStatistics.Of(points, 7)!;

        Assert.Equal(1.5, stats.Low);
        Assert.Equal(1.5, stats.High);
        Assert.Null(stats.Change);
    }

    [Fact]
    public void Of_NoValidPoint_Null()
    {
        Assert.Null(RateWindowStatistics.Of([], 7));
        Assert.Null(RateWindowStatistics.Of([P(0, 0)], 30));
    }

    [Fact]
    public void Of_NonPositiveDays_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => RateWindowStatistics.Of([P(0, 1)], 0));
    }
}
