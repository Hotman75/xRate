using xRate.Core.Charting;
using static xRate.Core.Tests.Charting.MultiChartTestData;

namespace xRate.Core.Tests.Charting;

/// <summary>Phase 11 §3.4 : graphe Comparer (X sur l'union des dates, Y en % incluant 0, série tardive).</summary>
public class MultiChartGeometryTests
{
    private const double Tolerance = 1e-9;
    private static readonly ChartPadding Padding = new(10, 20, 30, 40);

    private static MultiChartLayout Build(double margin, params IReadOnlyList<NormalizedPoint>[] series) =>
        MultiChartGeometry.Build(series, 440, 260, Padding, margin);

    [Fact]
    public void AllPositive_ZeroLineAtBottom()
    {
        var layout = Build(0, Series((0, 0), (1, 5), (2, 10)));

        Assert.Equal((0.0, 10.0), (layout.ValueLow, layout.ValueHigh));
        Assert.Equal(260 - 40, layout.ZeroY, Tolerance);
        Assert.Equal(20, layout.Series[0].Samples[2].Position.Y, Tolerance);
    }

    [Fact]
    public void AllNegative_ZeroLineAtTop()
    {
        var layout = Build(0, Series((0, 0), (1, -5)));

        Assert.Equal((-5.0, 0.0), (layout.ValueLow, layout.ValueHigh));
        Assert.Equal(20, layout.ZeroY, Tolerance);
    }

    [Fact]
    public void Margin_WidensRangeAroundZeroAndExtremes()
    {
        var layout = Build(0.1, Series((0, 0), (1, 10)), Series((0, 0), (1, -10)));

        Assert.Equal(-12, layout.ValueLow, Tolerance);
        Assert.Equal(12, layout.ValueHigh, Tolerance);
        Assert.Equal(20 + 200 / 2.0, layout.ZeroY, Tolerance);
    }

    [Fact]
    public void FlatAtZero_RangeIsPlusMinusOne()
    {
        var layout = Build(0.08, Series((0, 0), (1, 0)));

        Assert.Equal((-1.0, 1.0), (layout.ValueLow, layout.ValueHigh));
    }

    [Fact]
    public void X_ByDateOverUnion_LateSeriesFromItsOwnDate()
    {
        var early = Series((0, 0), (10, 1), (20, 2), (30, 3));
        var late = Series((20, 0), (30, -1));

        var layout = Build(0, early, late);

        Assert.Equal(4, layout.Columns.Count);
        Assert.Equal(10, layout.Columns[0].X, Tolerance);
        Assert.Equal(410, layout.Columns[^1].X, Tolerance);
        Assert.Equal(layout.Columns[2].X, layout.Series[1].Samples[0].Position.X, Tolerance);
        Assert.Equal(layout.Series[1].Samples[0].Position, layout.Series[1].Path.Line[0]);
        Assert.False(layout.Series[0].StartsLate);
        Assert.True(layout.Series[1].StartsLate);
        Assert.Equal(Day0.AddDays(20), layout.Series[1].FirstDate);
        Assert.Equal(-1, layout.Series[1].Change);
    }

    [Fact]
    public void StartWithinSevenDays_IsNotLate()
    {
        var layout = Build(0, Series((0, 0), (30, 1)), Series((7, 0), (30, 1)));

        Assert.False(layout.Series[1].StartsLate);
    }

    [Fact]
    public void PathIsSmoothed_MinMaxInPercent()
    {
        var layout = Build(0, Series((0, 0), (1, 4), (2, -2), (3, 1)));

        var path = layout.Series[0].Path;
        Assert.Equal(4, path.Line.Count);
        Assert.Equal(3, path.Beziers.Count);
        Assert.Equal((-2.0, 4.0), (path.Min, path.Max));
    }

    [Fact]
    public void EmptySeries_KeepsItsSlot()
    {
        var layout = Build(0, Series((0, 0), (1, 1)), Series(), Series((0, 0), (1, 2)));

        Assert.Equal(3, layout.Series.Count);
        Assert.Equal([0, 1, 2], layout.Series.Select(s => s.Index));
        Assert.True(layout.Series[1].IsEmpty);
        Assert.Null(layout.Series[1].FirstDate);
        Assert.Empty(layout.Series[1].Path.Line);
    }

    [Fact]
    public void NonFinitePercentIgnored_DuplicateDateKeepsLast()
    {
        var points = new List<NormalizedPoint>
        {
            new(0, Day0, 1, 0),
            new(1, Day0.AddDays(1), 1, double.NaN),
            new(2, Day0.AddDays(2), 1.05, 5),
            new(3, Day0.AddDays(2), 1.06, 6),
        };

        var layout = Build(0, points);

        Assert.Equal([0, 3], layout.Series[0].Samples.Select(s => s.SourceIndex));
        Assert.Equal(2, layout.Columns.Count);
    }

    [Fact]
    public void SingleDate_FlatLineAcrossPlot()
    {
        var layout = Build(0, Series((0, 0)));

        var line = layout.Series[0].Path.Line;
        Assert.Equal(2, line.Count);
        Assert.Equal((10.0, 410.0), (line[0].X, line[1].X));
        Assert.Equal(210, layout.Columns[0].X, Tolerance);
    }

    [Fact]
    public void Ticks_ValuesInRange_DatesSnappedToColumns()
    {
        var layout = Build(0.08, Series(Enumerable.Range(0, 60).Select(i => (i, Math.Sin(i / 9.0) * 4)).ToArray()));

        Assert.InRange(layout.ValueTicks.Count, 2, 6);
        Assert.All(layout.ValueTicks, t => Assert.InRange(t.Value, layout.ValueLow, layout.ValueHigh));
        Assert.Equal(layout.ValueTicks.OrderBy(t => t.Value), layout.ValueTicks);
        Assert.InRange(layout.DateTicks.Count, 2, 5);
        Assert.All(layout.DateTicks, t => Assert.Contains(layout.Columns, c => c.Date == t.Date && c.X == t.X));
    }

    [Theory]
    [InlineData(30, 260)]   // largeur ≤ marges
    [InlineData(440, 50)]   // hauteur ≤ marges
    [InlineData(double.NaN, 260)]
    public void SurfaceTooSmall_EmptyLayoutWithOneSlotPerSeries(double width, double height)
    {
        var layout = MultiChartGeometry.Build([Series((0, 0), (1, 1)), Series((0, 0))], width, height, Padding);

        Assert.True(layout.IsEmpty);
        Assert.Equal(2, layout.Series.Count);
        Assert.All(layout.Series, s => Assert.True(s.IsEmpty));
    }

    [Fact]
    public void NoPoints_EmptyLayout()
    {
        Assert.True(Build(0, Series(), Series()).IsEmpty);
        Assert.True(MultiChartGeometry.Build([], 440, 260, Padding).IsEmpty);
    }

    [Fact]
    public void NegativeMargin_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => MultiChartGeometry.Build([Series((0, 0))], 440, 260, Padding, -0.1));
}
