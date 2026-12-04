using xRate.Core.Charting;
using xRate.Core.History;

namespace xRate.Core.Tests.Charting;

public class SeriesSamplerTests
{
    private static readonly DateOnly Start = new(2021, 12, 1);

    /// <summary>5 years of daily points with a sharp spike and dip hidden among noise.</summary>
    private static RatePoint[] FiveYears()
    {
        var points = new RatePoint[5 * 365];
        for (int i = 0; i < points.Length; i++)
        {
            double rate = 1.1 + 0.05 * Math.Sin(i / 90.0) + 0.002 * Math.Sin(i * 1.7);
            if (i == 777) rate = 1.4;  // spike
            if (i == 1234) rate = 0.8; // dip
            points[i] = new RatePoint(Start.AddDays(i), rate);
        }
        return points;
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(60)]
    [InlineData(240)]
    public void Downsample_ReturnsAtMostMaxPointsSortedWithFirstAndLast(int maxPoints)
    {
        var points = FiveYears();

        var result = SeriesSampler.Downsample(points, maxPoints);

        Assert.InRange(result.Count, 2, maxPoints);
        Assert.Equal(points[0], result[0]);
        Assert.Equal(points[^1], result[^1]);
        for (int i = 1; i < result.Count; i++) Assert.True(result[i].Date > result[i - 1].Date);
        Assert.All(result, p => Assert.Contains(p, points));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(60)]
    [InlineData(240)]
    public void Downsample_KeepsGlobalMinimumAndMaximum(int maxPoints)
    {
        var result = SeriesSampler.Downsample(FiveYears(), maxPoints);

        Assert.Contains(result, p => p.Rate == 1.4);
        Assert.Contains(result, p => p.Rate == 0.8);
    }

    [Fact]
    public void Downsample_SmoothTrend_KeepsExtremesWhenLttbAloneWouldMissThem()
    {
        // Monotonic ramp with a tiny minimum in the middle bucket: LTTB favours the ramp ends.
        var points = new RatePoint[100];
        for (int i = 0; i < points.Length; i++) points[i] = new RatePoint(Start.AddDays(i), 1 + i * 0.01);
        points[50] = new RatePoint(Start.AddDays(50), 0.999);

        var result = SeriesSampler.Downsample(points, 6);

        Assert.True(result.Count <= 6);
        Assert.Contains(points[50], result);
        Assert.Contains(points[^1], result);
    }

    [Fact]
    public void Downsample_ShortSeries_ReturnsCleanedCopy()
    {
        RatePoint[] points = [new(Start, 1.1), new(Start.AddDays(1), double.NaN), new(Start.AddDays(2), 1.2)];

        var result = SeriesSampler.Downsample(points, 10);

        Assert.Equal([points[0], points[2]], result);
    }

    [Fact]
    public void Downsample_EmptySeries_ReturnsEmpty()
    {
        Assert.Empty(SeriesSampler.Downsample([], 10));
    }

    [Fact]
    public void Downsample_FlatSeries_DoesNotThrow()
    {
        var points = MockupSeries.Daily(Enumerable.Repeat(1.0, 50).ToArray());

        var result = SeriesSampler.Downsample(points, 10);

        Assert.InRange(result.Count, 2, 10);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    [InlineData(-3)]
    public void Downsample_MaxPointsBelowTwo_Throws(int maxPoints)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SeriesSampler.Downsample(FiveYears(), maxPoints));
    }
}
