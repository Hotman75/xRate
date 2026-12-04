using xRate.Core.Charting;
using xRate.Core.History;

namespace xRate.Core.Tests.Charting;

/// <summary>Phase 7b, T6 : min, max, moyenne d'une série (première occurrence en cas d'égalité).</summary>
public class SeriesStatisticsTests
{
    private static RatePoint P(int day, double rate) => new(new DateOnly(2024, 3, day), rate);

    [Fact]
    public void Empty_GivesNull()
    {
        Assert.Null(SeriesStatistics.Of([]));
        Assert.Null(SeriesStatistics.Of([P(1, double.NaN), P(2, 0)]));
    }

    [Fact]
    public void MinMaxAverage()
    {
        var stats = SeriesStatistics.Of([P(1, 1.10), P(2, 1.05), P(3, 1.20), P(4, 1.15)]);

        Assert.NotNull(stats);
        Assert.Equal(P(2, 1.05), stats.Min);
        Assert.Equal(P(3, 1.20), stats.Max);
        Assert.Equal(1.125, stats.Average, precision: 12);
    }

    [Fact]
    public void Tie_KeepsTheFirstOccurrence()
    {
        var stats = SeriesStatistics.Of([P(1, 2), P(2, 1), P(3, 2), P(4, 1)]);

        Assert.Equal(new DateOnly(2024, 3, 2), stats!.Min.Date);
        Assert.Equal(new DateOnly(2024, 3, 1), stats.Max.Date);
    }

    [Fact]
    public void InvalidPoints_AreIgnored()
    {
        var stats = SeriesStatistics.Of([P(1, double.NaN), P(2, 3), P(3, double.PositiveInfinity), P(4, 1)]);

        Assert.Equal(1, stats!.Min.Rate);
        Assert.Equal(3, stats.Max.Rate);
        Assert.Equal(2, stats.Average, precision: 12);
    }

    [Fact]
    public void SinglePoint()
    {
        var stats = SeriesStatistics.Of([P(5, 1.5)]);
        Assert.Equal(stats!.Min, stats.Max);
        Assert.Equal(1.5, stats.Average);
    }
}
