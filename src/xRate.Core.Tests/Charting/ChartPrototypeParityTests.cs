using xRate.Core.Charting;

namespace xRate.Core.Tests.Charting;

/// <summary>Same curve as the mockups (lib.js) and the validated prototype, to 0.01 px.</summary>
public class ChartPrototypeParityTests
{
    private const double Tolerance = 0.01;

    private static ChartLayout BuildMockup(double width = MockupSeries.Width, double height = MockupSeries.Height) =>
        ChartGeometry.Build(
            MockupSeries.Daily(MockupSeries.EurUsdMonth),
            width,
            height,
            new ChartPadding(0, MockupSeries.PadTop, 0, MockupSeries.PadBottom),
            valueMargin: 0);

    [Fact]
    public void Build_MockupSeries_MatchesLibJsPathCoordinates()
    {
        var layout = BuildMockup();

        double[] expected = MockupSeries.Numbers(MockupSeries.LibJsPath);
        double[] actual = MockupSeries.Numbers(ChartPathMarkup.Line(layout.Path, decimals: 6));

        Assert.Equal(expected.Length, actual.Length);
        for (int i = 0; i < expected.Length; i++)
            Assert.Equal(expected[i], actual[i], Tolerance);
    }

    [Fact]
    public void Line_MockupSeriesWithTwoDecimals_IsIdenticalToLibJs()
    {
        Assert.Equal(MockupSeries.LibJsPath, ChartPathMarkup.Line(BuildMockup().Path));
    }

    [Theory]
    [InlineData(392, 150)]
    [InlineData(300, 120)]
    [InlineData(812, 260)]
    public void Build_MockupSeries_MatchesPrototypeAlgorithm(double width, double height)
    {
        var layout = BuildMockup(width, height);
        var pts = MockupSeries.PrototypeProject(MockupSeries.EurUsdMonth, width, height, MockupSeries.PadTop, MockupSeries.PadBottom);
        var beziers = MockupSeries.PrototypeBeziers(pts);

        Assert.Equal(pts.Length, layout.Path.Line.Count);
        for (int i = 0; i < pts.Length; i++)
        {
            Assert.Equal(pts[i].X, layout.Path.Line[i].X, Tolerance);
            Assert.Equal(pts[i].Y, layout.Path.Line[i].Y, Tolerance);
            Assert.Equal(layout.Path.Line[i], layout.Samples[i].Position);
        }
        Assert.Equal(beziers.Length, layout.Path.Beziers.Count);
        for (int i = 0; i < beziers.Length; i++)
        {
            var (c1, c2, end) = layout.Path.Beziers[i];
            Assert.Equal(beziers[i].C1.X, c1.X, Tolerance);
            Assert.Equal(beziers[i].C1.Y, c1.Y, Tolerance);
            Assert.Equal(beziers[i].C2.X, c2.X, Tolerance);
            Assert.Equal(beziers[i].C2.Y, c2.Y, Tolerance);
            Assert.Equal(beziers[i].End.X, end.X, Tolerance);
            Assert.Equal(beziers[i].End.Y, end.Y, Tolerance);
        }
    }

    [Fact]
    public void Build_MockupSeries_DateTicksMatchPrototypeAxis()
    {
        var layout = BuildMockup();
        int n = MockupSeries.EurUsdMonth.Length;
        // Prototype: indices round(k * (n - 1) / 4), k = 0..4 → 0, 7, 14, 22, 29.
        int[] expected = [0, 7, 14, 22, 29];

        Assert.Equal(expected.Length, layout.DateTicks.Count);
        for (int k = 0; k < expected.Length; k++)
        {
            Assert.Equal(MockupSeries.Start.AddDays(expected[k]), layout.DateTicks[k].Date);
            Assert.Equal(expected[k] / (double)(n - 1) * MockupSeries.Width, layout.DateTicks[k].X, Tolerance);
        }
    }

    [Fact]
    public void Area_MockupSeries_ClosesDownToTheBottomLikeThePrototype()
    {
        var area = ChartPathMarkup.Area(BuildMockup());

        Assert.StartsWith(MockupSeries.LibJsPath, area);
        Assert.EndsWith(" L392.00,150.00 L0.00,150.00 Z", area);
    }
}
