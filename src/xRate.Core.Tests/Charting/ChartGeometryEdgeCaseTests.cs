using xRate.Core.Charting;
using xRate.Core.History;

namespace xRate.Core.Tests.Charting;

public class ChartGeometryEdgeCaseTests
{
    private const double Tolerance = 1e-9;
    private static readonly DateOnly Day = new(2026, 11, 2);

    [Fact]
    public void Build_NoPoint_ReturnsEmptyLayout()
    {
        var layout = ChartGeometry.Build([], 300, 100, ChartPadding.HistoryChart);

        Assert.True(layout.IsEmpty);
        Assert.Empty(layout.Path.Line);
        Assert.Empty(layout.Path.Beziers);
        Assert.Empty(layout.AreaClosing);
        Assert.Empty(layout.ValueTicks);
        Assert.Empty(layout.DateTicks);
        Assert.Equal(string.Empty, ChartPathMarkup.Line(layout.Path));
        Assert.Equal(string.Empty, ChartPathMarkup.Area(layout));
    }

    [Fact]
    public void Build_OnlyInvalidRates_ReturnsEmptyLayout()
    {
        RatePoint[] points =
        [
            new(Day, double.NaN), new(Day.AddDays(1), 0), new(Day.AddDays(2), -1.2),
            new(Day.AddDays(3), double.PositiveInfinity), new(Day.AddDays(4), double.NegativeInfinity),
        ];

        Assert.True(ChartGeometry.Build(points, 300, 100, ChartPadding.None).IsEmpty);
    }

    [Theory]
    [InlineData(0, 100)]
    [InlineData(300, 0)]
    [InlineData(-5, 100)]
    [InlineData(double.NaN, 100)]
    [InlineData(300, double.PositiveInfinity)]
    [InlineData(300, 40)] // padding 34 + 6 leaves no room
    public void Build_NoRoom_ReturnsEmptyLayout(double width, double height)
    {
        var layout = ChartGeometry.Build(MockupSeries.Daily([1.0, 1.1]), width, height, ChartPadding.HistoryChart);

        Assert.True(layout.IsEmpty);
        Assert.Empty(layout.Path.Line);
    }

    [Fact]
    public void Build_OnePoint_DrawsCenteredFlatLine()
    {
        var layout = ChartGeometry.Build([new RatePoint(Day, 1.0942)], 200, 100, new ChartPadding(10, 30, 10, 10));

        Assert.Single(layout.Samples);
        var sample = layout.Samples[0];
        Assert.Equal(100, sample.Position.X, Tolerance);            // horizontally centered
        Assert.Equal(30 + 60 / 2.0, sample.Position.Y, Tolerance);  // vertically centered in the plot area
        Assert.Equal([new ChartPoint(10, 60), new ChartPoint(190, 60)], layout.Path.Line);
        Assert.Single(layout.Path.Beziers);
        Assert.Equal(new ChartPoint(190, 60), layout.Path.Beziers[0].End);
        Assert.Equal(1.0942, layout.Path.Min);
        Assert.Equal(1.0942, layout.Path.Max);
        Assert.InRange(layout.ValueTicks.Count, 3, 4);
        Assert.Equal([new ChartDateTick(Day, 100)], layout.DateTicks);
    }

    [Fact]
    public void Build_TwoPoints_SpansWholeWidthWithOneSegment()
    {
        var layout = ChartGeometry.Build(MockupSeries.Daily([1.0, 2.0]), 100, 50, ChartPadding.None, valueMargin: 0);

        Assert.Equal([new ChartPoint(0, 50), new ChartPoint(100, 0)], layout.Path.Line);
        var (c1, c2, end) = Assert.Single(layout.Path.Beziers);
        Assert.Equal(new ChartPoint(18, 41), c1);
        Assert.Equal(new ChartPoint(82, 9), c2);
        Assert.Equal(new ChartPoint(100, 0), end);
        Assert.Equal(2, layout.DateTicks.Count);
    }

    [Fact]
    public void Build_FlatSeries_DrawsLineInTheMiddle()
    {
        var layout = ChartGeometry.Build(MockupSeries.Daily([1.25, 1.25, 1.25, 1.25]), 120, 100, ChartPadding.HistoryChart);

        Assert.All(layout.Path.Line, p => Assert.Equal(34 + 60 / 2.0, p.Y, Tolerance));
        Assert.All(layout.Path.Line, p => Assert.False(double.IsNaN(p.X) || double.IsNaN(p.Y)));
        Assert.Equal(1.25, (layout.ValueLow + layout.ValueHigh) / 2, Tolerance);
        Assert.Contains(layout.ValueTicks, t => Math.Abs(t.Value - 1.25) < Tolerance);
    }

    [Fact]
    public void Build_InvalidPointsInside_AreSkipped()
    {
        RatePoint[] points =
        [
            new(Day, 1.0),
            new(Day.AddDays(1), double.NaN),
            new(Day.AddDays(2), 0),
            new(Day.AddDays(3), 2.0),
        ];

        var layout = ChartGeometry.Build(points, 300, 100, ChartPadding.None, valueMargin: 0);

        Assert.Equal(2, layout.Samples.Count);
        Assert.Equal(300, layout.Samples[1].Position.X, Tolerance);
        Assert.Equal(1.0, layout.Path.Min);
        Assert.Equal(2.0, layout.Path.Max);
    }

    [Fact]
    public void Build_UnsortedAndDuplicateDates_AreSortedAndDeduplicated()
    {
        RatePoint[] points =
        [
            new(Day.AddDays(2), 1.3),
            new(Day, 1.1),
            new(Day.AddDays(1), 1.2),
            new(Day, 1.15), // same date again: last occurrence wins
        ];

        var layout = ChartGeometry.Build(points, 100, 100, ChartPadding.None);

        Assert.Equal([Day, Day.AddDays(1), Day.AddDays(2)], layout.Samples.Select(s => s.Date));
        Assert.Equal(1.15, layout.Samples[0].Rate);
        Assert.Equal(3, layout.Samples[0].SourceIndex);
    }

    [Fact]
    public void Build_NegativeValueMargin_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ChartGeometry.Build(MockupSeries.Daily([1.0, 2.0]), 100, 100, ChartPadding.None, valueMargin: -0.1));
    }

    [Fact]
    public void Build_NullPoints_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => ChartGeometry.Build(null!, 100, 100, ChartPadding.None));
    }
}
