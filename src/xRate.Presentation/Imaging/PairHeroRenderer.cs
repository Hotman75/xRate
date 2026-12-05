using xRate.Core.Charting;
using xRate.Core.History;

namespace xRate.Presentation.Imaging;

/// <summary>
/// Hero image of a currency pair for the Command Palette Details pane: blue card, smoothed curve of the series (accent
/// stroke, gradient fill under it), final dot colored by the trend (first vs last point). No text: the figures are in
/// the Markdown body. Without a drawable series, a static banner (card and a soft decorative wave). Pure code.
/// </summary>
/// <remarks>
/// Geometry follows the Details pane mockup (card 324 × 148 design units, radius 8, stroke 2.4, dot 4.6 with a 2 ring
/// and a 9 halo), scaled uniformly to the requested size. The curve reuses <see cref="ChartGeometry"/> (sanitizing, date
/// projection, k = 0.18 smoothing), with the room the mockup gave to the title, value and badge handed back to the curve.
/// </remarks>
public static class PairHeroRenderer
{
    /// <summary>Default width: twice the mockup card, sharp at 200 % scaling.</summary>
    public const int DefaultWidth = 648;

    /// <summary>Default height: twice the mockup card.</summary>
    public const int DefaultHeight = 296;

    /// <summary>Width of the mockup card, in design units.</summary>
    internal const double DesignWidth = 324;

    /// <summary>Height of the mockup card, in design units.</summary>
    internal const double DesignHeight = 148;

    private const double CornerRadius = 8;
    private const double StrokeWidth = 2.4;
    private const double DotRadius = 4.6;
    private const double DotRingWidth = 2;
    private const double HaloRadius = 9;
    private const double HaloOpacity = 0.22;

    /// <summary>Curve padding inside the card (design units): room for the dot halo on the right, air above and below.</summary>
    private static readonly ChartPadding CurvePadding = new(Left: 14, Top: 30, Right: 16, Bottom: 26);

    /// <summary>PNG of <paramref name="series"/> (any order; invalid rates are ignored).</summary>
    /// <exception cref="ArgumentOutOfRangeException">Non-positive size.</exception>
    public static byte[] Render(IReadOnlyList<RatePoint> series, HeroTheme theme, int width = DefaultWidth, int height = DefaultHeight) =>
        Compose(series, theme, width, height).Raster.ToPng();

    /// <summary>PNG of a series of evenly spaced values (oldest first; NaN, infinite and ≤ 0 values are ignored).</summary>
    /// <exception cref="ArgumentOutOfRangeException">Non-positive size.</exception>
    public static byte[] Render(IReadOnlyList<double> series, HeroTheme theme, int width = DefaultWidth, int height = DefaultHeight) =>
        Render(ToPoints(series), theme, width, height);

    /// <summary>PNG of the static banner shown when there is no series.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Non-positive size.</exception>
    public static byte[] RenderBanner(HeroTheme theme, int width = DefaultWidth, int height = DefaultHeight) =>
        Compose([], theme, width, height).Raster.ToPng();

    /// <summary>Draws the hero; the scene keeps the geometry for tests.</summary>
    internal static HeroScene Compose(IReadOnlyList<RatePoint> series, HeroTheme theme, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(series);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        var palette = HeroPalette.For(theme);
        double scale = Math.Min(width / DesignWidth, height / DesignHeight);
        var raster = new SparklineRaster(width, height);
        double radius = CornerRadius * scale;

        raster.FillRoundedRect(0, 0, width, height, radius,
            LinearGradient.BoundingBoxDiagonal(0, 0, width, height, palette.CardFrom, palette.CardTo));
        raster.SetClipRoundedRect(0, 0, width, height, radius);

        var padding = new ChartPadding(
            CurvePadding.Left * scale, CurvePadding.Top * scale, CurvePadding.Right * scale, CurvePadding.Bottom * scale);
        var layout = ChartGeometry.Build(series, width, height, padding, valueMargin: 0);

        HeroScene scene;
        if (layout.IsEmpty || layout.Path.Line.Count == 0)
        {
            DrawBanner(raster, palette, scale);
            scene = new HeroScene(raster, [], null, TrendDirection.Flat, IsBanner: true);
        }
        else
        {
            var direction = TrendCalculator.Compute(series)?.Direction ?? TrendDirection.Flat;
            var line = BezierFlattener.Flatten(layout.Path.Line[0], layout.Path.Beziers);
            // Fill anchored at the plot top: same as the curve top for a moving series, half strength for a flat one.
            DrawCurve(raster, line, height, palette.Line, palette.FillTop, StrokeWidth * scale, fillFrom: padding.Top);
            // A single point is drawn as a flat line: its dot sits at the right end, like the last point of a series.
            ChartPoint last = line[^1];
            DrawDot(raster, palette, scale, last, palette.DotFor(direction));
            scene = new HeroScene(raster, line, last, direction, IsBanner: false);
        }

        raster.ResetClip();
        raster.StrokeRoundedRect(0, 0, width, height, radius, Math.Max(1, scale * 0.5), palette.Edge);
        return scene;
    }

    /// <summary>
    /// Gradient fill under the curve, full strength at <paramref name="fillFrom"/> (default: the curve's highest point) and
    /// transparent at the card bottom, then the stroke on top.
    /// </summary>
    private static void DrawCurve(
        SparklineRaster raster, List<ChartPoint> line, double bottom, RgbaColor stroke, RgbaColor fillTop, double strokeWidth,
        double? fillFrom = null)
    {
        double top = double.MaxValue;
        foreach (var p in line) top = Math.Min(top, p.Y);

        var area = new List<ChartPoint>(line.Count + 2);
        area.AddRange(line);
        area.Add(new ChartPoint(line[^1].X, bottom));
        area.Add(new ChartPoint(line[0].X, bottom));
        raster.FillPolygon(area, LinearGradient.Vertical(Math.Min(top, fillFrom ?? top), bottom, fillTop, fillTop.WithOpacity(0)));
        raster.StrokePolyline(line, strokeWidth, stroke);
    }

    /// <summary>Final dot: soft halo, ring in the card color, trend-colored core.</summary>
    private static void DrawDot(SparklineRaster raster, HeroPalette palette, double scale, ChartPoint at, RgbaColor color)
    {
        raster.FillCircle(at.X, at.Y, HaloRadius * scale, color.WithOpacity(HaloOpacity));
        raster.FillCircle(at.X, at.Y, (DotRadius + DotRingWidth / 2) * scale, palette.DotRing);
        raster.FillCircle(at.X, at.Y, (DotRadius - DotRingWidth / 2) * scale, color);
    }

    /// <summary>No series: two soft waves across the card, the front one with its fading fill, no dot.</summary>
    private static void DrawBanner(SparklineRaster raster, HeroPalette palette, double scale)
    {
        int width = raster.Width, height = raster.Height;
        var back = Wave(width, height, midline: 0.50, amplitude: 0.10, cycles: 1.15, phase: 1.9);
        var front = Wave(width, height, midline: 0.62, amplitude: 0.12, cycles: 0.85, phase: 0.2);
        DrawCurve(raster, back, height, palette.Line.WithOpacity(0.18), palette.FillTop.WithOpacity(0.35), StrokeWidth * scale);
        DrawCurve(raster, front, height, palette.Line.WithOpacity(0.45), palette.FillTop.WithOpacity(0.7), StrokeWidth * scale);
    }

    /// <summary>Sine wave across the full card width (fractions of the height), one point every 2 px.</summary>
    private static List<ChartPoint> Wave(int width, int height, double midline, double amplitude, double cycles, double phase)
    {
        int count = Math.Max(2, width / 2 + 1);
        var points = new List<ChartPoint>(count);
        for (int i = 0; i < count; i++)
        {
            double x = (double)i / (count - 1) * width;
            double y = height * (midline + amplitude * Math.Sin(phase + 2 * Math.PI * cycles * x / width));
            points.Add(new ChartPoint(x, y));
        }
        return points;
    }

    /// <summary>Evenly spaced values as one point per day (the dates only drive the X spacing).</summary>
    private static List<RatePoint> ToPoints(IReadOnlyList<double> series)
    {
        ArgumentNullException.ThrowIfNull(series);
        var origin = new DateOnly(2000, 1, 1);
        var points = new List<RatePoint>(series.Count);
        for (int i = 0; i < series.Count; i++) points.Add(new RatePoint(origin.AddDays(i), series[i]));
        return points;
    }
}
