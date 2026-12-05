using xRate.Core.Charting;
using xRate.Presentation.Imaging;
using xRate.Presentation.Tests.Imaging.Text;

namespace xRate.Presentation.Tests.Imaging;

public sealed class PairHeroRendererCaptionTests
{
    private static readonly HeroCaption Up = new("EUR → USD · 30 days", "1.0834", "▲ 0.42% 7d", TrendDirection.Up);

    private static HeroScene Compose(HeroCaption? caption, FakeTextRasterizer? text = null, HeroTheme theme = HeroTheme.Dark) =>
        PairHeroRenderer.Compose(
            HeroSeries.Rising(), theme, PairHeroRenderer.DefaultWidth, PairHeroRenderer.CaptionedHeight, caption, text ?? new FakeTextRasterizer());

    [Theory]
    [InlineData(HeroTheme.Light)]
    [InlineData(HeroTheme.Dark)]
    public void Render_Captioned_DefaultSizeIsAValidPng(HeroTheme theme)
    {
        var image = PngTestDecoder.Decode(PairHeroRenderer.Render(HeroSeries.Rising(), theme, Up, new FakeTextRasterizer()));

        Assert.Equal(PairHeroRenderer.DefaultWidth, image.Width);
        Assert.Equal(PairHeroRenderer.CaptionedHeight, image.Height);
    }

    [Fact]
    public void Compose_Text_RasterizedAtTwiceTheDesignSize()
    {
        var text = new FakeTextRasterizer();

        Compose(Up, text);

        Assert.Contains(text.Calls, c => c.Text == Up.Value && c.PixelSize == 60);
        Assert.Contains(text.Calls, c => c.Text == Up.Label && c.PixelSize == 24);
        Assert.Contains(text.Calls, c => c.Text == Up.Badge && c.PixelSize == 24);
    }

    [Fact]
    public void Compose_LabelAboveValue_LeftAligned_TextAboveTheCurve()
    {
        HeroScene scene = Compose(Up);

        HeroTextLayout layout = Assert.IsType<HeroTextLayout>(scene.Text);
        Assert.Equal(32, layout.Label.X);
        Assert.Equal(32, layout.Value.X);
        Assert.True(layout.Label.Bottom <= layout.Value.Y + 4, $"label {layout.Label} above value {layout.Value}");
        double curveTop = scene.Line.Min(p => p.Y);
        Assert.True(layout.Value.Bottom < curveTop, $"value {layout.Value} above the curve top {curveTop}");
    }

    [Fact]
    public void Compose_Badge_RightAligned_TextCenteredInThePill()
    {
        HeroTextLayout layout = Compose(Up).Text!;

        PixelRect pill = Assert.IsType<PixelRect>(layout.Badge);
        PixelRect ink = Assert.IsType<PixelRect>(layout.BadgeText);
        Assert.InRange(pill.Right, PairHeroRenderer.DefaultWidth - 33, PairHeroRenderer.DefaultWidth - 31);
        Assert.Equal(44, pill.Height);
        Assert.InRange((ink.X + ink.Right) / 2.0 - (pill.X + pill.Right) / 2.0, -1, 1);
        Assert.InRange((ink.Y + ink.Bottom) / 2.0 - (pill.Y + pill.Bottom) / 2.0, -1, 1);
        Assert.False(pill.Intersects(layout.Value));
    }

    [Theory]
    [InlineData(TrendDirection.Up, 0x0F7B0Fu)]
    [InlineData(TrendDirection.Down, 0xC42B1Cu)]
    public void Render_Badge_GreenOrRedWithWhiteText(TrendDirection direction, uint fill)
    {
        HeroScene scene = Compose(Up with { BadgeDirection = direction });
        var image = PngTestDecoder.Decode(scene.Raster.ToPng());
        PixelRect pill = scene.Text!.Badge!.Value;
        PixelRect ink = scene.Text.BadgeText!.Value;

        AssertClose(RgbaColor.FromRgb(fill), image.Pixel(pill.X + pill.Width / 2, pill.Y + 3), 2);
        AssertClose(new RgbaColor(255, 255, 255), image.Pixel(ink.X + ink.Width / 2, ink.Y + ink.Height / 2), 2);
    }

    [Theory]
    [InlineData(HeroTheme.Light)]
    [InlineData(HeroTheme.Dark)]
    public void Render_Value_InThePaletteValueColor(HeroTheme theme)
    {
        HeroScene scene = Compose(Up, theme: theme);
        var image = PngTestDecoder.Decode(scene.Raster.ToPng());
        PixelRect value = scene.Text!.Value;

        AssertClose(HeroPalette.For(theme).Value, image.Pixel(value.X + value.Width / 2, value.Y + value.Height / 2), 2);
    }

    [Fact]
    public void Compose_NoBadge_NoPill()
    {
        HeroTextLayout layout = Compose(Up with { Badge = null }).Text!;

        Assert.Null(layout.Badge);
        Assert.Null(layout.BadgeText);
    }

    [Fact]
    public void Compose_BadgeFails_TextWithoutBadge()
    {
        HeroTextLayout? layout = Compose(Up, new FakeTextRasterizer { Fails = t => t == Up.Badge }).Text;

        Assert.NotNull(layout);
        Assert.Null(layout.Badge);
    }

    [Fact]
    public void Compose_BadgeOverlappingTheValue_IsOmitted()
    {
        HeroTextLayout layout = Compose(Up with { Value = "123,456,789.0123" }).Text!;

        Assert.Null(layout.Badge);
    }

    [Fact]
    public void Compose_ValueFails_SameAsWithoutCaption()
    {
        HeroScene scene = Compose(Up, new FakeTextRasterizer { Fails = t => t == Up.Value });
        HeroScene plain = PairHeroRenderer.Compose(HeroSeries.Rising(), HeroTheme.Dark, PairHeroRenderer.DefaultWidth, PairHeroRenderer.CaptionedHeight);

        Assert.Null(scene.Text);
        Assert.Equal(plain.Raster.ToPng(), scene.Raster.ToPng());
    }

    [Fact]
    public void Compose_LabelFails_NoText()
    {
        Assert.Null(Compose(Up, new FakeTextRasterizer { Fails = t => t == Up.Label }).Text);
    }

    [Fact]
    public void Compose_NoRasterizer_NoText()
    {
        HeroScene scene = PairHeroRenderer.Compose(
            HeroSeries.Rising(), HeroTheme.Dark, PairHeroRenderer.DefaultWidth, PairHeroRenderer.CaptionedHeight, Up, text: null);

        Assert.Null(scene.Text);
    }

    [Fact]
    public void Compose_Banner_KeepsItsCaption()
    {
        HeroScene scene = PairHeroRenderer.Compose(
            [], HeroTheme.Light, PairHeroRenderer.DefaultWidth, PairHeroRenderer.CaptionedHeight, new HeroCaption("EUR → USD", "1.0834"), new FakeTextRasterizer());

        Assert.True(scene.IsBanner);
        Assert.NotNull(scene.Text);
    }

    [Fact]
    public void Render_DifferentCaption_DifferentPicture()
    {
        var text = new FakeTextRasterizer();
        byte[] a = PairHeroRenderer.Render(HeroSeries.Rising(), HeroTheme.Dark, Up, text);
        // The fake draws boxes: a different text must differ in length to differ in pixels.
        byte[] b = PairHeroRenderer.Render(HeroSeries.Rising(), HeroTheme.Dark, Up with { Value = "1.08345" }, text);
        byte[] c = PairHeroRenderer.Render(HeroSeries.Rising(), HeroTheme.Dark, Up with { BadgeDirection = TrendDirection.Down }, text);

        Assert.NotEqual(a, b);
        Assert.NotEqual(a, c);
    }

    private static void AssertClose(RgbaColor expected, RgbaColor actual, int tolerance) =>
        Assert.True(
            Math.Abs(expected.R - actual.R) <= tolerance && Math.Abs(expected.G - actual.G) <= tolerance
            && Math.Abs(expected.B - actual.B) <= tolerance && actual.A == 255,
            $"expected ~{expected}, got {actual}");
}
