using xRate.Core.Charting;
using xRate.Core.History;

namespace xRate.Core.Tests.Charting;

public class ChartHitTesterTests
{
    private static readonly DateOnly Day = new(2026, 11, 2);

    // Points at X = 0, 100, 400 (weekend gap between the 2nd and the 3rd).
    private static ChartLayout GapLayout() => ChartGeometry.Build(
        [new RatePoint(Day, 1.10), new RatePoint(Day.AddDays(1), 1.20), new RatePoint(Day.AddDays(4), 1.15)],
        400, 100, ChartPadding.None);

    [Theory]
    [InlineData(-50, 0)]
    [InlineData(0, 0)]
    [InlineData(49, 0)]
    [InlineData(50, 0)]  // tie → earlier point
    [InlineData(51, 1)]
    [InlineData(249, 1)]
    [InlineData(251, 2)]
    [InlineData(400, 2)]
    [InlineData(9999, 2)]
    public void Nearest_UsesProjectedXNotIndex(double x, int expectedIndex)
    {
        var hit = ChartHitTester.Nearest(GapLayout(), x);

        Assert.NotNull(hit);
        Assert.Equal(expectedIndex, hit.Value.Index);
    }

    [Fact]
    public void Nearest_ReturnsDateRateAndPosition()
    {
        var layout = GapLayout();

        var hit = ChartHitTester.Nearest(layout, 380)!.Value;

        Assert.Equal(Day.AddDays(4), hit.Sample.Date);
        Assert.Equal(1.15, hit.Sample.Rate);
        Assert.Equal(layout.Samples[2].Position, hit.Sample.Position);
        Assert.Equal(2, hit.Sample.SourceIndex);
    }

    [Fact]
    public void Nearest_MockupSeries_FindsTwelveNovemberAtIndex13()
    {
        var layout = ChartGeometry.Build(MockupSeries.Daily(MockupSeries.EurUsdMonth), 392, 150, ChartPadding.HistoryChart, 0);
        double x13 = 13 / 29.0 * 392;

        var hit = ChartHitTester.Nearest(layout, x13 + 3)!.Value;

        Assert.Equal(13, hit.Index);
        Assert.Equal(new DateOnly(2026, 11, 12), hit.Sample.Date);
        Assert.Equal(1.0942, hit.Sample.Rate);
    }

    [Fact]
    public void Nearest_EmptyLayoutOrNaN_ReturnsNull()
    {
        Assert.Null(ChartHitTester.Nearest(ChartLayout.Empty(100, 100), 10));
        Assert.Null(ChartHitTester.Nearest(GapLayout(), double.NaN));
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 2)]
    public void At_ClampsIndexForArrowKeys(int index, int expected)
    {
        Assert.Equal(expected, ChartHitTester.At(GapLayout(), index)!.Value.Index);
    }

    [Fact]
    public void At_EmptyLayout_ReturnsNull()
    {
        Assert.Null(ChartHitTester.At(ChartLayout.Empty(100, 100), 0));
    }
}
