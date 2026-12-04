using xRate.Core.Charting;
using xRate.Core.History;

namespace xRate.Core.Tests.Charting;

/// <summary>Phase 11 §3.4 : variation en % depuis le premier point de la fenêtre.</summary>
public class SeriesNormalizerTests
{
    private const double Tolerance = 1e-9;

    private static DateOnly D(int day) => new(2026, 1, day);

    [Fact]
    public void FirstPointIsZero_OthersRelativeToIt()
    {
        var result = SeriesNormalizer.Normalize([new(D(1), 1.0), new(D(2), 1.1), new(D(3), 0.9)]);

        Assert.Equal([0, 10, -10], result.Select(p => Math.Round(p.Percent, 9)));
        Assert.Equal([1.0, 1.1, 0.9], result.Select(p => p.Rate));
    }

    [Fact]
    public void InvalidPointsDropped_UnsortedSorted_SourceIndexKept()
    {
        var result = SeriesNormalizer.Normalize([new(D(3), 3.0), new(D(1), double.NaN), new(D(2), 2.0), new(D(4), -1)]);

        Assert.Equal([D(2), D(3)], result.Select(p => p.Date));
        Assert.Equal([2, 0], result.Select(p => p.SourceIndex));
        Assert.Equal(50, result[1].Percent, Tolerance);
    }

    [Fact]
    public void WindowFrom_LastEarlierPointBecomesReference()
    {
        RatePoint[] points = [new(D(1), 1.0), new(D(3), 2.0), new(D(5), 4.0)];

        var inside = SeriesNormalizer.Normalize(points, D(4));
        var exact = SeriesNormalizer.Normalize(points, D(3));
        var before = SeriesNormalizer.Normalize(points, new DateOnly(2025, 12, 1));

        Assert.Equal([D(3), D(5)], inside.Select(p => p.Date));
        Assert.Equal(100, inside[1].Percent, Tolerance);
        Assert.Equal(inside, exact);
        Assert.Equal(3, before.Count);
        Assert.Equal(300, before[2].Percent, Tolerance);
    }

    [Fact]
    public void AllPointsBeforeWindow_KeepsLastAtZero()
    {
        var result = SeriesNormalizer.Normalize([new(D(1), 1.0), new(D(2), 1.5)], D(20));

        var only = Assert.Single(result);
        Assert.Equal((D(2), 0.0), (only.Date, only.Percent));
    }

    [Fact]
    public void Empty_GivesEmpty()
    {
        Assert.Empty(SeriesNormalizer.Normalize([]));
        Assert.Empty(SeriesNormalizer.Normalize([new(D(1), 0)]));
    }

    [Fact]
    public void PercentChange_Formula() => Assert.Equal(-25, SeriesNormalizer.PercentChange(4, 3), Tolerance);
}
