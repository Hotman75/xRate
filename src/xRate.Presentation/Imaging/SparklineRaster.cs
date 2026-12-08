using xRate.Core.Charting;
using xRate.Presentation.Imaging.Text;

namespace xRate.Presentation.Imaging;

/// <summary>
/// Small anti-aliased RGBA canvas for sparkline cards: polyline stroke of any width (round caps and joins), filled
/// polygon, filled circle, rounded rectangle (fill, inner stroke, clip), solid or linear-gradient paint, source-over
/// compositing, text coverage masks (<see cref="FillMask"/>). Pure managed code, no font engine, no reflection.
/// </summary>
/// <remarks>
/// Pixel (x, y) covers [x, x + 1) × [y, y + 1); its center is (x + 0.5, y + 0.5). Each shape first builds an exact or
/// analytic coverage mask (distance fields for strokes, circles and rounded rectangles; 16 sub-scanlines with exact
/// horizontal coverage for polygons), then composites its paint once through it, so overlapping segments of one stroke
/// never darken their joints. Colors are kept premultiplied in floating point and converted to straight RGBA8 on output.
/// </remarks>
public sealed class SparklineRaster
{
    private const int SubScanlines = 16;

    private readonly float[] _pixels;   // premultiplied RGBA in [0, 1]
    private readonly float[] _coverage; // scratch mask of the shape being drawn, always zero between calls
    private float[]? _clip;             // optional coverage multiplier of every drawing call

    /// <summary>New transparent canvas.</summary>
    public SparklineRaster(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        Width = width;
        Height = height;
        _pixels = new float[checked(width * height * 4)];
        _coverage = new float[checked(width * height)];
    }

    /// <summary>Width in pixels.</summary>
    public int Width { get; }

    /// <summary>Height in pixels.</summary>
    public int Height { get; }

    /// <summary>Replaces every pixel by <paramref name="color"/> (ignores the clip).</summary>
    public void Clear(RgbaColor color)
    {
        var c = Premultiplied.From(color);
        for (int i = 0; i < _pixels.Length; i += 4)
        {
            _pixels[i] = c.R;
            _pixels[i + 1] = c.G;
            _pixels[i + 2] = c.B;
            _pixels[i + 3] = c.A;
        }
    }

    /// <summary>
    /// Restricts the next drawing calls to the given rounded rectangle (anti-aliased edge); an empty rectangle
    /// (width or height not positive) clips everything out.
    /// </summary>
    public void SetClipRoundedRect(double x, double y, double width, double height, double radius)
    {
        var clip = new float[Width * Height];
        if (!IsDrawable(width, height))
        {
            _clip = clip;
            return;
        }
        for (int py = 0; py < Height; py++)
            for (int px = 0; px < Width; px++)
                clip[py * Width + px] = Coverage(RoundedRectDistance(px + 0.5, py + 0.5, x, y, width, height, radius));
        _clip = clip;
    }

    /// <summary>Removes the clip set by <see cref="SetClipRoundedRect"/>.</summary>
    public void ResetClip() => _clip = null;

    /// <summary>Fills a rounded rectangle with a solid color.</summary>
    public void FillRoundedRect(double x, double y, double width, double height, double radius, RgbaColor color) =>
        FillRoundedRect(x, y, width, height, radius, Paint.Solid(color));

    /// <summary>Fills a rounded rectangle with a linear gradient.</summary>
    public void FillRoundedRect(double x, double y, double width, double height, double radius, LinearGradient gradient) =>
        FillRoundedRect(x, y, width, height, radius, Paint.Of(gradient));

    /// <summary>Strokes the inside of a rounded rectangle's outline (the stroke never spills outside the rectangle).</summary>
    public void StrokeRoundedRect(double x, double y, double width, double height, double radius, double thickness, RgbaColor color)
    {
        if (!(thickness > 0) || !IsDrawable(width, height)) return;
        var box = Bounds.Of(x, y, x + width, y + height, Width, Height);
        for (int py = box.Y0; py < box.Y1; py++)
            for (int px = box.X0; px < box.X1; px++)
            {
                double d = RoundedRectDistance(px + 0.5, py + 0.5, x, y, width, height, radius);
                _coverage[py * Width + px] = Math.Max(0, Coverage(d) - Coverage(d + thickness));
            }
        Composite(box, Paint.Solid(color));
    }

    /// <summary>Strokes a polyline with round caps and joins; widths below 1 px fade the stroke instead of thinning it.</summary>
    public void StrokePolyline(IReadOnlyList<ChartPoint> points, double width, RgbaColor color) =>
        StrokePolyline(points, width, Paint.Solid(color));

    /// <summary>Strokes a polyline with a gradient paint.</summary>
    public void StrokePolyline(IReadOnlyList<ChartPoint> points, double width, LinearGradient gradient) =>
        StrokePolyline(points, width, Paint.Of(gradient));

    /// <summary>Fills a polygon (non-zero winding, implicitly closed) with a solid color.</summary>
    public void FillPolygon(IReadOnlyList<ChartPoint> points, RgbaColor color) => FillPolygon(points, Paint.Solid(color));

    /// <summary>Fills a polygon (non-zero winding, implicitly closed) with a linear gradient.</summary>
    public void FillPolygon(IReadOnlyList<ChartPoint> points, LinearGradient gradient) => FillPolygon(points, Paint.Of(gradient));

    /// <summary>Fills a circle.</summary>
    public void FillCircle(double centerX, double centerY, double radius, RgbaColor color)
    {
        if (!(radius > 0)) return;
        var box = Bounds.Of(centerX - radius - 1, centerY - radius - 1, centerX + radius + 1, centerY + radius + 1, Width, Height);
        for (int py = box.Y0; py < box.Y1; py++)
            for (int px = box.X0; px < box.X1; px++)
            {
                double dx = px + 0.5 - centerX, dy = py + 0.5 - centerY;
                _coverage[py * Width + px] = Coverage(Math.Sqrt(dx * dx + dy * dy) - radius);
            }
        Composite(box, Paint.Solid(color));
    }

    /// <summary>
    /// Paints <paramref name="color"/> through a text coverage mask whose top-left corner is at pixel
    /// (<paramref name="x"/>, <paramref name="y"/>) (whole pixels: text stays as crisp as the mask). Honors the clip.
    /// </summary>
    public void FillMask(TextMask mask, int x, int y, RgbaColor color)
    {
        ArgumentNullException.ThrowIfNull(mask);
        var box = Bounds.Of(x, y, (double)x + mask.Width, (double)y + mask.Height, Width, Height);
        for (int py = box.Y0; py < box.Y1; py++)
            for (int px = box.X0; px < box.X1; px++)
                _coverage[py * Width + px] = mask.AlphaAt(px - x, py - y) / 255f;
        Composite(box, Paint.Solid(color));
    }

    /// <summary>Straight-alpha color of a pixel.</summary>
    public RgbaColor GetPixel(int x, int y)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(x);
        ArgumentOutOfRangeException.ThrowIfNegative(y);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(x, Width);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(y, Height);
        int i = (y * Width + x) * 4;
        return Premultiplied.ToStraight(_pixels[i], _pixels[i + 1], _pixels[i + 2], _pixels[i + 3]);
    }

    /// <summary>The image as straight-alpha RGBA8, row-major, top-down (input of <see cref="PngEncoder.Encode"/>).</summary>
    public byte[] ToRgba()
    {
        var bytes = new byte[checked(Width * Height * 4)];
        for (int i = 0; i < _pixels.Length; i += 4)
        {
            var c = Premultiplied.ToStraight(_pixels[i], _pixels[i + 1], _pixels[i + 2], _pixels[i + 3]);
            bytes[i] = c.R;
            bytes[i + 1] = c.G;
            bytes[i + 2] = c.B;
            bytes[i + 3] = c.A;
        }
        return bytes;
    }

    /// <summary>The image encoded as PNG.</summary>
    public byte[] ToPng() => PngEncoder.Encode(ToRgba(), Width, Height);

    private void FillRoundedRect(double x, double y, double width, double height, double radius, Paint paint)
    {
        if (!IsDrawable(width, height)) return;
        var box = Bounds.Of(x, y, x + width, y + height, Width, Height);
        for (int py = box.Y0; py < box.Y1; py++)
            for (int px = box.X0; px < box.X1; px++)
                _coverage[py * Width + px] = Coverage(RoundedRectDistance(px + 0.5, py + 0.5, x, y, width, height, radius));
        Composite(box, paint);
    }

    private void StrokePolyline(IReadOnlyList<ChartPoint> points, double width, Paint paint)
    {
        ArgumentNullException.ThrowIfNull(points);
        if (points.Count == 0 || !(width > 0)) return;
        double half = Math.Max(width, 1) / 2;
        float fade = (float)Math.Min(width, 1);
        var all = Bounds.Empty;

        for (int s = 0; s < Math.Max(1, points.Count - 1); s++)
        {
            ChartPoint a = points[s], b = points[Math.Min(s + 1, points.Count - 1)];
            var box = Bounds.Of(
                Math.Min(a.X, b.X) - half - 1, Math.Min(a.Y, b.Y) - half - 1,
                Math.Max(a.X, b.X) + half + 1, Math.Max(a.Y, b.Y) + half + 1, Width, Height);
            all = all.Union(box);
            for (int py = box.Y0; py < box.Y1; py++)
                for (int px = box.X0; px < box.X1; px++)
                {
                    float c = Coverage(SegmentDistance(px + 0.5, py + 0.5, a, b) - half) * fade;
                    int i = py * Width + px;
                    if (c > _coverage[i]) _coverage[i] = c;
                }
        }
        Composite(all, paint);
    }

    private void FillPolygon(IReadOnlyList<ChartPoint> points, Paint paint)
    {
        ArgumentNullException.ThrowIfNull(points);
        if (points.Count < 3) return;
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        foreach (var p in points)
        {
            if (!double.IsFinite(p.X) || !double.IsFinite(p.Y)) return;
            minX = Math.Min(minX, p.X);
            minY = Math.Min(minY, p.Y);
            maxX = Math.Max(maxX, p.X);
            maxY = Math.Max(maxY, p.Y);
        }
        var box = Bounds.Of(minX, minY, maxX + 1, maxY + 1, Width, Height);
        var crossings = new List<Crossing>();
        const float weight = 1f / SubScanlines;

        for (int py = box.Y0; py < box.Y1; py++)
        {
            for (int s = 0; s < SubScanlines; s++)
            {
                double sy = py + (s + 0.5) / SubScanlines;
                crossings.Clear();
                for (int e = 0; e < points.Count; e++)
                {
                    ChartPoint a = points[e], b = points[(e + 1) % points.Count];
                    int direction = a.Y <= sy && b.Y > sy ? 1 : b.Y <= sy && a.Y > sy ? -1 : 0;
                    if (direction == 0) continue;
                    crossings.Add(new Crossing(a.X + (sy - a.Y) * (b.X - a.X) / (b.Y - a.Y), direction));
                }
                crossings.Sort(static (l, r) => l.X.CompareTo(r.X));

                int winding = 0;
                double start = 0;
                foreach (var c in crossings)
                {
                    int before = winding;
                    winding += c.Direction;
                    if (before == 0 && winding != 0) start = c.X;
                    else if (before != 0 && winding == 0) AddSpan(box, py, start, c.X, weight);
                }
            }
        }
        Composite(box, paint);
    }

    /// <summary>
    /// Adds the exact horizontal coverage of [<paramref name="x0"/>, <paramref name="x1"/>) on row <paramref name="py"/>,
    /// clamped to <paramref name="box"/>: <see cref="Composite"/> only clears the mask inside it.
    /// </summary>
    private void AddSpan(Bounds box, int py, double x0, double x1, float weight)
    {
        x0 = Math.Max(box.X0, x0);
        x1 = Math.Min(box.X1, x1);
        if (!(x1 > x0)) return;
        int i0 = (int)x0, i1 = (int)x1, row = py * Width;
        if (i0 == i1)
        {
            _coverage[row + i0] += (float)(x1 - x0) * weight;
            return;
        }
        _coverage[row + i0] += (float)(i0 + 1 - x0) * weight;
        for (int i = i0 + 1; i < i1; i++) _coverage[row + i] += weight;
        if (i1 < box.X1) _coverage[row + i1] += (float)(x1 - i1) * weight;
    }

    /// <summary>True for a rectangle with a positive finite width and height (anything else draws nothing).</summary>
    private static bool IsDrawable(double width, double height) =>
        width > 0 && height > 0 && double.IsFinite(width) && double.IsFinite(height);

    /// <summary>Composites <paramref name="paint"/> through the coverage mask inside <paramref name="box"/>, then clears the mask.</summary>
    private void Composite(Bounds box, Paint paint)
    {
        for (int py = box.Y0; py < box.Y1; py++)
        {
            for (int px = box.X0; px < box.X1; px++)
            {
                int i = py * Width + px;
                float coverage = Math.Min(_coverage[i], 1f);
                _coverage[i] = 0;
                if (_clip is not null) coverage *= _clip[i];
                if (coverage <= 0) continue;

                var c = paint.At(px + 0.5, py + 0.5);
                float r = c.R * coverage, g = c.G * coverage, b = c.B * coverage, a = c.A * coverage;
                float keep = 1 - a;
                int p = i * 4;
                _pixels[p] = r + _pixels[p] * keep;
                _pixels[p + 1] = g + _pixels[p + 1] * keep;
                _pixels[p + 2] = b + _pixels[p + 2] * keep;
                _pixels[p + 3] = a + _pixels[p + 3] * keep;
            }
        }
    }

    /// <summary>Coverage of a pixel whose center is at signed distance <paramref name="distance"/> from a shape (negative inside).</summary>
    private static float Coverage(double distance) => (float)Math.Clamp(0.5 - distance, 0, 1);

    /// <summary>Signed distance from (px, py) to a rounded rectangle (negative inside).</summary>
    internal static double RoundedRectDistance(double px, double py, double x, double y, double width, double height, double radius)
    {
        double hw = width / 2, hh = height / 2;
        // Max(0, …): an empty rectangle must not make Math.Clamp throw (min > max).
        double r = Math.Clamp(radius, 0, Math.Max(0, Math.Min(hw, hh)));
        double qx = Math.Abs(px - (x + hw)) - (hw - r);
        double qy = Math.Abs(py - (y + hh)) - (hh - r);
        double ox = Math.Max(qx, 0), oy = Math.Max(qy, 0);
        return Math.Sqrt(ox * ox + oy * oy) + Math.Min(Math.Max(qx, qy), 0) - r;
    }

    /// <summary>Distance from (px, py) to the segment [a, b].</summary>
    internal static double SegmentDistance(double px, double py, ChartPoint a, ChartPoint b)
    {
        double vx = b.X - a.X, vy = b.Y - a.Y;
        double lengthSquared = vx * vx + vy * vy;
        double t = lengthSquared > 0 ? Math.Clamp(((px - a.X) * vx + (py - a.Y) * vy) / lengthSquared, 0, 1) : 0;
        double dx = px - (a.X + t * vx), dy = py - (a.Y + t * vy);
        return Math.Sqrt(dx * dx + dy * dy);
    }

    private readonly record struct Crossing(double X, int Direction);

    /// <summary>Pixel rectangle [X0, X1) × [Y0, Y1) clamped to the canvas.</summary>
    private readonly record struct Bounds(int X0, int Y0, int X1, int Y1)
    {
        public static Bounds Empty => new(int.MaxValue, int.MaxValue, int.MinValue, int.MinValue);

        public static Bounds Of(double x0, double y0, double x1, double y1, int width, int height)
        {
            if (!double.IsFinite(x0) || !double.IsFinite(y0) || !double.IsFinite(x1) || !double.IsFinite(y1)) return new(0, 0, 0, 0);
            return new(
                (int)Math.Clamp(Math.Floor(x0), 0, width), (int)Math.Clamp(Math.Floor(y0), 0, height),
                (int)Math.Clamp(Math.Ceiling(x1), 0, width), (int)Math.Clamp(Math.Ceiling(y1), 0, height));
        }

        public Bounds Union(Bounds other) => new(
            Math.Min(X0, other.X0), Math.Min(Y0, other.Y0), Math.Max(X1, other.X1), Math.Max(Y1, other.Y1));
    }

    /// <summary>Premultiplied color in [0, 1].</summary>
    private readonly record struct Premultiplied(float R, float G, float B, float A)
    {
        public static Premultiplied From(RgbaColor c)
        {
            float a = c.A / 255f;
            return new(c.R / 255f * a, c.G / 255f * a, c.B / 255f * a, a);
        }

        public static Premultiplied Lerp(Premultiplied from, Premultiplied to, float t) => new(
            from.R + (to.R - from.R) * t, from.G + (to.G - from.G) * t, from.B + (to.B - from.B) * t, from.A + (to.A - from.A) * t);

        public static RgbaColor ToStraight(float r, float g, float b, float a)
        {
            if (a <= 0) return RgbaColor.Transparent;
            return new(ToByte(r / a), ToByte(g / a), ToByte(b / a), ToByte(a));
        }

        private static byte ToByte(float unit) => (byte)MathF.Round(Math.Clamp(unit, 0f, 1f) * 255f);
    }

    /// <summary>Solid color or linear gradient.</summary>
    private readonly struct Paint
    {
        private readonly Premultiplied _from, _to;
        private readonly LinearGradient? _gradient;

        private Paint(Premultiplied from, Premultiplied to, LinearGradient? gradient)
        {
            _from = from;
            _to = to;
            _gradient = gradient;
        }

        public static Paint Solid(RgbaColor color)
        {
            var c = Premultiplied.From(color);
            return new(c, c, null);
        }

        public static Paint Of(LinearGradient gradient) =>
            new(Premultiplied.From(gradient.From), Premultiplied.From(gradient.To), gradient);

        public Premultiplied At(double x, double y) => _gradient is { } g
            ? Premultiplied.Lerp(_from, _to, (float)g.PositionAt(x, y))
            : _from;
    }
}
