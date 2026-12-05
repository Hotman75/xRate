using xRate.Core.Charting;
using xRate.Core.History;
using xRate.Presentation.Imaging;

namespace xRate.Presentation.Tests.Imaging;

public sealed class PairHeroRendererTests
{
    [Theory]
    [InlineData(HeroTheme.Light)]
    [InlineData(HeroTheme.Dark)]
    public void Render_DefaultSize_IsAValidPng(HeroTheme theme)
    {
        var image = PngTestDecoder.Decode(PairHeroRenderer.Render(HeroSeries.Rising(), theme));

        Assert.Equal(PairHeroRenderer.DefaultWidth, image.Width);
        Assert.Equal(PairHeroRenderer.DefaultHeight, image.Height);
    }

    [Fact]
    public void Render_CustomSize_IsHonored()
    {
        var image = PngTestDecoder.Decode(PairHeroRenderer.Render(HeroSeries.Rising(), HeroTheme.Dark, 320, 120));

        Assert.Equal(320, image.Width);
        Assert.Equal(120, image.Height);
    }

    [Theory]
    [InlineData(HeroTheme.Light)]
    [InlineData(HeroTheme.Dark)]
    public void Render_RoundedCornersAreTransparent_CardIsOpaque(HeroTheme theme)
    {
        var image = PngTestDecoder.Decode(PairHeroRenderer.Render(HeroSeries.Rising(), theme));

        Assert.Equal(0, image.Pixel(0, 0).A);
        Assert.Equal(0, image.Pixel(image.Width - 1, image.Height - 1).A);
        Assert.Equal(255, image.Pixel(image.Width / 2, 6).A);
    }

    [Fact]
    public void Render_Background_MatchesTheCardGradient()
    {
        var dark = PngTestDecoder.Decode(PairHeroRenderer.Render(HeroSeries.Rising(), HeroTheme.Dark));
        var light = PngTestDecoder.Decode(PairHeroRenderer.Render(HeroSeries.Rising(), HeroTheme.Light));

        // Near the top-left corner, inside the edge: close to the first stop of the card gradient.
        AssertClose(HeroPalette.Dark.CardFrom, dark.Pixel(12, 12), 6);
        AssertClose(HeroPalette.Light.CardFrom, light.Pixel(12, 12), 6);
    }

    [Theory]
    [InlineData(HeroTheme.Light)]
    [InlineData(HeroTheme.Dark)]
    public void Render_StrokeIsDrawnOnTheCurve(HeroTheme theme)
    {
        var scene = PairHeroRenderer.Compose(HeroSeries.Rising(), theme, PairHeroRenderer.DefaultWidth, PairHeroRenderer.DefaultHeight);
        var image = PngTestDecoder.Decode(scene.Raster.ToPng());
        var palette = HeroPalette.For(theme);

        foreach (double fraction in new[] { 0.2, 0.4, 0.6 })
        {
            var p = scene.Line[(int)(scene.Line.Count * fraction)];
            AssertClose(palette.Line, image.Pixel((int)p.X, (int)p.Y), 12);
        }
    }

    [Theory]
    [InlineData(HeroTheme.Light)]
    [InlineData(HeroTheme.Dark)]
    public void Render_FillUnderTheCurve_TintsTowardsTheAccent(HeroTheme theme)
    {
        var scene = PairHeroRenderer.Compose(HeroSeries.Rising(), theme, PairHeroRenderer.DefaultWidth, PairHeroRenderer.DefaultHeight);
        var image = PngTestDecoder.Decode(scene.Raster.ToPng());
        var p = scene.Line[scene.Line.Count / 2];
        int x = (int)p.X;

        var above = image.Pixel(x, (int)p.Y - 20);
        var below = image.Pixel(x, (int)p.Y + 20);

        var accent = HeroPalette.For(theme).Line;
        Assert.True(Distance(below, accent) < Distance(above, accent), $"below {below} should be nearer {accent} than above {above}");
    }

    [Fact]
    public void Render_FillFadesTowardsTheBottom()
    {
        var scene = PairHeroRenderer.Compose(HeroSeries.Rising(), HeroTheme.Dark, PairHeroRenderer.DefaultWidth, PairHeroRenderer.DefaultHeight);
        var image = PngTestDecoder.Decode(scene.Raster.ToPng());
        var p = scene.Line[scene.Line.Count / 2];
        int x = (int)p.X;
        var accent = HeroPalette.Dark.Line;

        // Distance to the accent grows (weakly) from just under the stroke down to the bottom edge.
        double previous = 0;
        for (int y = (int)p.Y + 8; y < image.Height - 4; y += 6)
        {
            double d = Distance(image.Pixel(x, y), accent);
            Assert.True(d >= previous - 2, $"fill strengthens at y={y}");
            previous = d;
        }
    }

    [Theory]
    [InlineData(HeroTheme.Light)]
    [InlineData(HeroTheme.Dark)]
    public void Render_FinalDot_UsesTheTrendColor(HeroTheme theme)
    {
        var palette = HeroPalette.For(theme);

        AssertDot(HeroSeries.Rising(), theme, TrendDirection.Up, palette.Up);
        AssertDot(HeroSeries.Falling(), theme, TrendDirection.Down, palette.Down);
        AssertDot(HeroSeries.Flat(), theme, TrendDirection.Flat, palette.Line);
    }

    [Fact]
    public void Render_FlatSeries_IsAHorizontalLine()
    {
        var scene = PairHeroRenderer.Compose(HeroSeries.Flat(), HeroTheme.Dark, PairHeroRenderer.DefaultWidth, PairHeroRenderer.DefaultHeight);

        Assert.False(scene.IsBanner);
        Assert.All(scene.Line, p => Assert.Equal(scene.Line[0].Y, p.Y, 6));
    }

    [Fact]
    public void Render_SinglePoint_DrawsAFlatLineWithTheDotOnTheRight()
    {
        var scene = PairHeroRenderer.Compose(
            [new RatePoint(new DateOnly(2026, 12, 4), 1.0834)], HeroTheme.Light, PairHeroRenderer.DefaultWidth, PairHeroRenderer.DefaultHeight);

        Assert.False(scene.IsBanner);
        Assert.Equal(TrendDirection.Flat, scene.Direction);
        Assert.NotNull(scene.LastPoint);
        Assert.True(scene.LastPoint.Value.X > PairHeroRenderer.DefaultWidth * 0.9);
        Assert.True(scene.Line[0].X < PairHeroRenderer.DefaultWidth * 0.1);
    }

    [Theory]
    [MemberData(nameof(BannerInputs))]
    public void Render_NoDrawableSeries_RendersTheBanner(double[] rates)
    {
        var points = HeroSeries.Build(i => rates[i], rates.Length);

        var scene = PairHeroRenderer.Compose(points, HeroTheme.Dark, PairHeroRenderer.DefaultWidth, PairHeroRenderer.DefaultHeight);

        Assert.True(scene.IsBanner);
        Assert.Null(scene.LastPoint);
        var image = PngTestDecoder.Decode(scene.Raster.ToPng());
        Assert.Equal(255, image.Pixel(image.Width / 2, image.Height / 2).A);
    }

    public static TheoryData<double[]> BannerInputs => new()
    {
        Array.Empty<double>(),
        new[] { double.NaN, double.PositiveInfinity, 0, -1 },
    };

    [Fact]
    public void RenderBanner_EqualsRenderOfAnEmptySeries()
    {
        Assert.Equal(PairHeroRenderer.Render(Array.Empty<RatePoint>(), HeroTheme.Light), PairHeroRenderer.RenderBanner(HeroTheme.Light));
    }

    [Fact]
    public void Render_InvalidPointsAreIgnored()
    {
        var clean = HeroSeries.Rising();
        var noisy = new List<RatePoint>(clean);
        noisy.Insert(5, new RatePoint(new DateOnly(2026, 1, 1).AddDays(-400), double.NaN));
        noisy.Add(new RatePoint(new DateOnly(2030, 1, 1), -3));

        Assert.Equal(PairHeroRenderer.Render(clean, HeroTheme.Dark), PairHeroRenderer.Render(noisy, HeroTheme.Dark));
    }

    [Fact]
    public void Render_UnsortedInput_EqualsSorted()
    {
        var sorted = HeroSeries.Falling();
        var shuffled = sorted.OrderBy(p => p.Date.Day % 7).ThenByDescending(p => p.Date).ToList();

        Assert.Equal(PairHeroRenderer.Render(sorted, HeroTheme.Light), PairHeroRenderer.Render(shuffled, HeroTheme.Light));
    }

    [Fact]
    public void Render_DoubleOverload_EqualsDailyPoints()
    {
        var points = HeroSeries.Rising();
        var values = points.ConvertAll(p => p.Rate);

        Assert.Equal(PairHeroRenderer.Render(points, HeroTheme.Dark), PairHeroRenderer.Render(values, HeroTheme.Dark));
    }

    [Fact]
    public void Render_IsDeterministic_AndThemesDiffer()
    {
        byte[] first = PairHeroRenderer.Render(HeroSeries.Rising(), HeroTheme.Dark);

        Assert.Equal(first, PairHeroRenderer.Render(HeroSeries.Rising(), HeroTheme.Dark));
        Assert.NotEqual(first, PairHeroRenderer.Render(HeroSeries.Rising(), HeroTheme.Light));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(8, 4)]
    [InlineData(2000, 40)]
    public void Render_ExtremeSizes_DoNotThrow(int width, int height)
    {
        var image = PngTestDecoder.Decode(PairHeroRenderer.Render(HeroSeries.Rising(), HeroTheme.Dark, width, height));

        Assert.Equal(width, image.Width);
        Assert.Equal(height, image.Height);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(10, 0)]
    public void Render_NonPositiveSize_Throws(int width, int height) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => PairHeroRenderer.Render(HeroSeries.Rising(), HeroTheme.Dark, width, height));

    private static void AssertDot(List<RatePoint> series, HeroTheme theme, TrendDirection direction, RgbaColor expected)
    {
        var scene = PairHeroRenderer.Compose(series, theme, PairHeroRenderer.DefaultWidth, PairHeroRenderer.DefaultHeight);
        Assert.Equal(direction, scene.Direction);
        var dot = scene.LastPoint!.Value;
        var image = PngTestDecoder.Decode(scene.Raster.ToPng());
        AssertClose(expected, image.Pixel((int)dot.X, (int)dot.Y), 4);
    }

    private static void AssertClose(RgbaColor expected, RgbaColor actual, int tolerance)
    {
        Assert.True(
            Math.Abs(expected.R - actual.R) <= tolerance && Math.Abs(expected.G - actual.G) <= tolerance
            && Math.Abs(expected.B - actual.B) <= tolerance && actual.A == 255,
            $"expected ~{expected}, got {actual}");
    }

    private static double Distance(RgbaColor a, RgbaColor b) =>
        Math.Sqrt((a.R - b.R) * (a.R - b.R) + (a.G - b.G) * (a.G - b.G) + (a.B - b.B) * (a.B - b.B));
}
