using xRate.Core.Charting;
using xRate.Presentation.Imaging;

namespace xRate.Presentation.Tests.Imaging;

public sealed class SparklineRasterTests
{
    private static readonly RgbaColor Red = RgbaColor.FromRgb(0xFF0000);
    private static readonly RgbaColor Blue = RgbaColor.FromRgb(0x0000FF);
    private static readonly RgbaColor White = RgbaColor.FromRgb(0xFFFFFF);

    [Fact]
    public void NewCanvas_IsTransparent()
    {
        var raster = new SparklineRaster(4, 4);

        Assert.All(raster.ToRgba(), b => Assert.Equal(0, b));
    }

    [Fact]
    public void FillCircle_InsideOpaque_OutsideUntouched_EdgePartial()
    {
        var raster = new SparklineRaster(40, 40);

        raster.FillCircle(20.5, 20.5, 10, Red);

        Assert.Equal(Red, raster.GetPixel(20, 20));
        Assert.Equal(0, raster.GetPixel(2, 2).A);
        // Pixel center (30.5, 20.5) lies exactly on the circle: half covered.
        byte edge = raster.GetPixel(30, 20).A;
        Assert.InRange(edge, 60, 200);
    }

    [Fact]
    public void SourceOver_HalfTransparentOnOpaque_Blends()
    {
        var raster = new SparklineRaster(2, 2);
        raster.Clear(White);

        raster.FillRoundedRect(0, 0, 2, 2, 0, Red.WithOpacity(0.5));

        var p = raster.GetPixel(0, 0);
        Assert.Equal(255, p.A);
        Assert.Equal(255, p.R);
        Assert.InRange(p.G, 126, 129);
        Assert.InRange(p.B, 126, 129);
    }

    [Fact]
    public void StrokePolyline_CoversTheLineAndFadesAway()
    {
        var raster = new SparklineRaster(60, 20);

        raster.StrokePolyline([new ChartPoint(5, 10), new ChartPoint(55, 10)], 4, Blue);

        Assert.Equal(Blue, raster.GetPixel(30, 9));
        Assert.Equal(Blue, raster.GetPixel(30, 10));
        Assert.Equal(0, raster.GetPixel(30, 2).A);
        Assert.Equal(0, raster.GetPixel(30, 17).A);
        // Round caps: the pixel just past the end is partly covered, far past it is empty.
        Assert.InRange(raster.GetPixel(56, 9).A, 1, 254);
        Assert.Equal(0, raster.GetPixel(59, 9).A);
    }

    [Fact]
    public void StrokePolyline_JointsAreNotDoubleBlended()
    {
        var raster = new SparklineRaster(40, 40);

        raster.StrokePolyline([new ChartPoint(5, 20), new ChartPoint(20, 20), new ChartPoint(35, 20)], 6, Blue.WithOpacity(0.5));

        // Same alpha on the joint as in the middle of a segment.
        Assert.Equal(raster.GetPixel(12, 19).A, raster.GetPixel(20, 19).A);
    }

    [Fact]
    public void StrokePolyline_DiagonalIsAntiAliased()
    {
        var raster = new SparklineRaster(50, 50);

        raster.StrokePolyline([new ChartPoint(5, 5), new ChartPoint(45, 37)], 2.4, Blue);

        var alphas = raster.ToRgba().Where((_, i) => i % 4 == 3).ToArray();
        Assert.Contains(alphas, a => a is > 20 and < 235);
    }

    [Fact]
    public void FillPolygon_VerticalGradient_IsMonotonic()
    {
        var raster = new SparklineRaster(20, 50);

        raster.FillPolygon(
            [new ChartPoint(0, 0), new ChartPoint(20, 0), new ChartPoint(20, 50), new ChartPoint(0, 50)],
            LinearGradient.Vertical(0, 50, Red, Red.WithOpacity(0)));

        int previous = 256;
        for (int y = 0; y < 50; y++)
        {
            int alpha = raster.GetPixel(10, y).A;
            Assert.True(alpha <= previous, $"alpha rises at y={y}");
            previous = alpha;
        }
        Assert.True(raster.GetPixel(10, 0).A > 240);
        Assert.True(raster.GetPixel(10, 49).A < 10);
        // Straight color stays pure red while fading (no dark fringe).
        Assert.Equal(255, raster.GetPixel(10, 40).R);
    }

    [Fact]
    public void FillPolygon_Triangle_HasPartialEdgesAndSolidInside()
    {
        var raster = new SparklineRaster(40, 40);

        raster.FillPolygon([new ChartPoint(2, 38), new ChartPoint(38, 38), new ChartPoint(20, 2)], Red);

        Assert.Equal(255, raster.GetPixel(20, 30).A);
        Assert.Equal(0, raster.GetPixel(3, 3).A);
        var alphas = raster.ToRgba().Where((_, i) => i % 4 == 3).ToArray();
        Assert.Contains(alphas, a => a is > 20 and < 235);
    }

    [Fact]
    public void FillPolygon_DegenerateInputs_DrawNothing()
    {
        var raster = new SparklineRaster(10, 10);

        raster.FillPolygon([new ChartPoint(1, 1), new ChartPoint(5, 5)], Red);
        raster.FillPolygon([new ChartPoint(1, 1), new ChartPoint(double.NaN, 5), new ChartPoint(8, 8)], Red);
        raster.StrokePolyline([], 3, Red);

        Assert.All(raster.ToRgba(), b => Assert.Equal(0, b));
    }

    [Fact]
    public void RoundedRectClip_CutsCornersAndKeepsCenter()
    {
        var raster = new SparklineRaster(40, 40);
        raster.SetClipRoundedRect(0, 0, 40, 40, 10);

        raster.FillRoundedRect(0, 0, 40, 40, 0, Red);

        Assert.Equal(0, raster.GetPixel(0, 0).A);
        Assert.Equal(255, raster.GetPixel(20, 20).A);
        Assert.Equal(255, raster.GetPixel(20, 0).A);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(10, 0)]
    [InlineData(-4, 10)]
    [InlineData(10, -4)]
    [InlineData(double.NaN, 10)]
    public void RoundedRect_EmptySize_DrawsNothingWithoutThrowing(double width, double height)
    {
        var raster = new SparklineRaster(10, 10);

        raster.FillRoundedRect(2, 2, width, height, 3, Red);
        raster.FillRoundedRect(2, 2, width, height, 3, LinearGradient.Vertical(0, 10, Red, Blue));
        raster.StrokeRoundedRect(2, 2, width, height, 3, 1, Red);

        Assert.All(raster.ToRgba(), b => Assert.Equal(0, b));
    }

    [Fact]
    public void RoundedRectClip_EmptySize_ClipsEverythingOut()
    {
        var raster = new SparklineRaster(10, 10);
        raster.SetClipRoundedRect(0, 0, -1, 10, 3);

        raster.FillRoundedRect(0, 0, 10, 10, 0, Red);

        Assert.All(raster.ToRgba(), b => Assert.Equal(0, b));
    }

    [Fact]
    public void RoundedRectDistance_NegativeSize_DoesNotThrow() =>
        Assert.True(double.IsFinite(SparklineRaster.RoundedRectDistance(1, 1, 0, 0, -2, -2, 5)));

    [Fact]
    public void FillPolygon_PartlyOutsideTheCanvas_StaysInside_AndLeavesNoResidue()
    {
        var raster = new SparklineRaster(20, 10);

        raster.FillPolygon([new ChartPoint(-30, 0), new ChartPoint(5, 0), new ChartPoint(5, 10), new ChartPoint(-30, 10)], Red);
        raster.FillPolygon([new ChartPoint(15, 0), new ChartPoint(60, 0), new ChartPoint(60, 10), new ChartPoint(15, 10)], Blue);
        raster.FillRoundedRect(0, 0, 20, 10, 0, Red.WithOpacity(0));

        Assert.Equal(Red, raster.GetPixel(0, 5));
        Assert.Equal(Blue, raster.GetPixel(19, 5));
        Assert.Equal(0, raster.GetPixel(10, 5).A);
    }

    [Fact]
    public void HugeCanvas_OverflowsInsteadOfWrapping() =>
        Assert.Throws<OverflowException>(() => new SparklineRaster(int.MaxValue, 2));

    [Fact]
    public void StrokeRoundedRect_StaysInside()
    {
        var raster = new SparklineRaster(30, 30);

        raster.StrokeRoundedRect(5, 5, 20, 20, 0, 1, Red);

        Assert.Equal(255, raster.GetPixel(15, 5).A);
        Assert.Equal(0, raster.GetPixel(15, 4).A);
        Assert.Equal(0, raster.GetPixel(15, 6).A);
        Assert.Equal(0, raster.GetPixel(15, 15).A);
    }

    [Fact]
    public void BoundingBoxDiagonal_CornersAreTheStops()
    {
        var gradient = LinearGradient.BoundingBoxDiagonal(0, 0, 300, 100, Red, Blue);

        Assert.Equal(0, gradient.PositionAt(0, 0), 6);
        Assert.Equal(1, gradient.PositionAt(300, 100), 6);
        Assert.Equal(0.5, gradient.PositionAt(300, 0), 6);
        Assert.Equal(0.5, gradient.PositionAt(0, 100), 6);
    }

    [Fact]
    public void ToPng_DecodesToTheSamePixels()
    {
        var raster = new SparklineRaster(30, 20);
        raster.FillCircle(15, 10, 6, Blue.WithOpacity(0.6));

        var image = PngTestDecoder.Decode(raster.ToPng());

        Assert.Equal(raster.ToRgba(), image.Rgba);
    }
}
