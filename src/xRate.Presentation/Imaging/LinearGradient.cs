using xRate.Core.Charting;

namespace xRate.Presentation.Imaging;

/// <summary>
/// Two-stop linear gradient in pixel space: <see cref="From"/> at <see cref="Start"/>, <see cref="To"/> at <see cref="End"/>,
/// padded beyond both ends. Interpolated in premultiplied space (no dark fringe towards a transparent stop).
/// </summary>
public readonly record struct LinearGradient(ChartPoint Start, ChartPoint End, RgbaColor From, RgbaColor To)
{
    /// <summary>Vertical gradient from <paramref name="top"/> (at y = <paramref name="y0"/>) to <paramref name="bottom"/> (at y = <paramref name="y1"/>).</summary>
    public static LinearGradient Vertical(double y0, double y1, RgbaColor top, RgbaColor bottom) =>
        new(new ChartPoint(0, y0), new ChartPoint(0, y1), top, bottom);

    /// <summary>
    /// Top-left to bottom-right gradient of a box, like SVG <c>x1=0 y1=0 x2=1 y2=1</c> in object bounding box units: the
    /// iso-color lines run parallel to the box's other diagonal, whatever its aspect ratio.
    /// </summary>
    public static LinearGradient BoundingBoxDiagonal(double x, double y, double width, double height, RgbaColor from, RgbaColor to)
    {
        // t = (u + v) / 2 with u = dx / width, v = dy / height  <=>  pixel-space vector k * (1 / width, 1 / height).
        double iw = 1 / width, ih = 1 / height;
        double k = 2 / (iw * iw + ih * ih);
        return new(new ChartPoint(x, y), new ChartPoint(x + k * iw, y + k * ih), from, to);
    }

    /// <summary>Gradient position of the point (<paramref name="x"/>, <paramref name="y"/>), clamped to [0, 1].</summary>
    public double PositionAt(double x, double y)
    {
        double dx = End.X - Start.X, dy = End.Y - Start.Y;
        double lengthSquared = dx * dx + dy * dy;
        if (!(lengthSquared > 0)) return 0;
        return Math.Clamp(((x - Start.X) * dx + (y - Start.Y) * dy) / lengthSquared, 0, 1);
    }
}
