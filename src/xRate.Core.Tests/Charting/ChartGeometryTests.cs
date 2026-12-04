using xRate.Core.Charting;
using xRate.Core.History;

namespace xRate.Core.Tests.Charting;

public class ChartGeometryTests
{
    private const double Tolerance = 1e-9;
    private static readonly DateOnly Monday = new(2026, 11, 2);

    [Fact]
    public void Build_DefaultMargin_WidensValueRangeBy8Percent()
    {
        var points = MockupSeries.Daily([1.0, 1.5, 2.0]);

        var layout = ChartGeometry.Build(points, 100, 100, ChartPadding.None);

        Assert.Equal(1.0 - 0.08, layout.ValueLow, Tolerance);
        Assert.Equal(2.0 + 0.08, layout.ValueHigh, Tolerance);
        Assert.Equal(1.0, layout.Path.Min);
        Assert.Equal(2.0, layout.Path.Max);
        // max is 8 / 116 of the height below the top, min the same above the bottom.
        Assert.Equal(100 * 0.08 / 1.16, layout.Samples[2].Position.Y, Tolerance);
        Assert.Equal(100 - 100 * 0.08 / 1.16, layout.Samples[0].Position.Y, Tolerance);
    }

    [Fact]
    public void Build_Padding_KeepsCurveInsidePlotArea()
    {
        var points = MockupSeries.Daily([3.0, 1.0, 2.0]);

        var layout = ChartGeometry.Build(points, 200, 100, new ChartPadding(10, 20, 30, 5), valueMargin: 0);

        Assert.Equal(10, layout.Path.Line[0].X, Tolerance);
        Assert.Equal(170, layout.Path.Line[^1].X, Tolerance);
        Assert.Equal(20, layout.Samples[0].Position.Y, Tolerance);  // max at the top padding
        Assert.Equal(95, layout.Samples[1].Position.Y, Tolerance);  // min at the bottom padding
        Assert.Equal(100, layout.BaselineY);
    }

    [Fact]
    public void Build_WeekendGap_ProjectsXByDateNotByIndex()
    {
        // Thu, Fri, Mon: the weekend keeps its width.
        RatePoint[] points =
        [
            new(Monday.AddDays(-4), 1.10),
            new(Monday.AddDays(-3), 1.11),
            new(Monday, 1.12),
        ];

        var layout = ChartGeometry.Build(points, 400, 100, ChartPadding.None);

        Assert.Equal(0, layout.Samples[0].Position.X, Tolerance);
        Assert.Equal(100, layout.Samples[1].Position.X, Tolerance);
        Assert.Equal(400, layout.Samples[2].Position.X, Tolerance);
    }

    [Fact]
    public void Build_Beziers_StartAtFirstPointAndEndOnEachPoint()
    {
        var points = MockupSeries.Daily([1.0, 1.2, 1.1, 1.3]);

        var layout = ChartGeometry.Build(points, 300, 100, ChartPadding.HistoryChart);

        Assert.Equal(layout.Path.Line.Count - 1, layout.Path.Beziers.Count);
        for (int i = 0; i < layout.Path.Beziers.Count; i++)
            Assert.Equal(layout.Path.Line[i + 1], layout.Path.Beziers[i].End);
        // First control point: p1 + (p2 - p0) * 0.18 with p0 = p1.
        var p1 = layout.Path.Line[0];
        var p2 = layout.Path.Line[1];
        Assert.Equal(p1.X + (p2.X - p1.X) * 0.18, layout.Path.Beziers[0].C1.X, Tolerance);
        Assert.Equal(p1.Y + (p2.Y - p1.Y) * 0.18, layout.Path.Beziers[0].C1.Y, Tolerance);
    }

    [Fact]
    public void Build_AreaClosing_GoesDownToBaselineAtBothEnds()
    {
        var layout = ChartGeometry.Build(MockupSeries.Daily([1.0, 2.0]), 50, 40, ChartPadding.None);

        Assert.Equal([new ChartPoint(50, 40), new ChartPoint(0, 40)], layout.AreaClosing);
    }

    [Fact]
    public void Build_ValueTicks_AreThreeOrFourRoundValuesInsideRange()
    {
        var layout = ChartGeometry.Build(MockupSeries.Daily(MockupSeries.EurUsdMonth), 392, 150, ChartPadding.HistoryChart);

        Assert.InRange(layout.ValueTicks.Count, 3, 4);
        foreach (var tick in layout.ValueTicks)
        {
            Assert.InRange(tick.Value, layout.ValueLow, layout.ValueHigh);
            Assert.InRange(tick.Y, 34, 144);
            Assert.Equal(tick.Value, Math.Round(tick.Value, layout.ValueTickDecimals));
        }
        // Reference range 1.09165..1.0969 (+8 %): steps of 0.002 → 1.092, 1.094, 1.096.
        Assert.Equal([1.092, 1.094, 1.096], layout.ValueTicks.Select(t => t.Value));
        Assert.Equal(3, layout.ValueTickDecimals);
        Assert.True(layout.ValueTicks[0].Y > layout.ValueTicks[^1].Y); // ascending values, Y pointing down
    }

    [Theory]
    [InlineData(0.0, 1.0)]
    [InlineData(1.0712, 1.0981)]
    [InlineData(140.2, 162.9)]
    [InlineData(0.00001234, 0.00001302)]
    [InlineData(25000, 98000)]
    [InlineData(0.99, 1.01)]
    public void NiceValueTicks_VariousRanges_ReturnThreeOrFourEvenlySpacedValues(double low, double high)
    {
        var (values, decimals) = NiceValueTicks.Compute(low, high);

        Assert.InRange(values.Count, 3, 4);
        double step = values[1] - values[0];
        for (int i = 0; i < values.Count; i++)
        {
            Assert.InRange(values[i], low - 1e-12, high + 1e-12);
            Assert.Equal(values[i], Math.Round(values[i], decimals));
            if (i > 0) Assert.Equal(step, values[i] - values[i - 1], step * 1e-6);
        }
    }

    [Fact]
    public void Build_LongSeries_ReturnsFiveDateTicksSpreadInTime()
    {
        // One year of weekdays.
        var points = new List<RatePoint>();
        for (var d = new DateOnly(2025, 12, 1); d <= new DateOnly(2026, 11, 30); d = d.AddDays(1))
            if (d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
                points.Add(new RatePoint(d, 1 + d.DayNumber % 17 / 100.0));

        var layout = ChartGeometry.Build(points, 360, 120, ChartPadding.HistoryChart);

        Assert.Equal(5, layout.DateTicks.Count);
        Assert.Equal(points[0].Date, layout.DateTicks[0].Date);
        Assert.Equal(points[^1].Date, layout.DateTicks[^1].Date);
        for (int k = 0; k < 5; k++)
            Assert.Equal(k * 90.0, layout.DateTicks[k].X, 2.0); // within 2 days of the quarter marks
    }

    [Fact]
    public void Build_SourceIndex_PointsBackToInputList()
    {
        RatePoint[] points =
        [
            new(Monday, double.NaN),
            new(Monday.AddDays(1), 1.1),
            new(Monday.AddDays(2), -3),
            new(Monday.AddDays(3), 1.2),
        ];

        var layout = ChartGeometry.Build(points, 100, 50, ChartPadding.None);

        Assert.Equal([1, 3], layout.Samples.Select(s => s.SourceIndex));
    }
}
