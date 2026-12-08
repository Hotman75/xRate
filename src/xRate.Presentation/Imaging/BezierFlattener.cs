using xRate.Core.Charting;

namespace xRate.Presentation.Imaging;

/// <summary>Turns the smoothed cubic segments of a <see cref="ChartPath"/> into a dense polyline for rasterization.</summary>
internal static class BezierFlattener
{
    /// <summary>Target length of a flattened step, in pixels.</summary>
    private const double StepLength = 1.5;

    /// <summary>
    /// Polyline through <paramref name="start"/> and every segment; each cubic is cut into steps of about
    /// <see cref="StepLength"/> px (measured on its control polygon, which bounds the curve length).
    /// </summary>
    public static List<ChartPoint> Flatten(ChartPoint start, IReadOnlyList<(ChartPoint C1, ChartPoint C2, ChartPoint End)> segments)
    {
        ArgumentNullException.ThrowIfNull(segments);
        var points = new List<ChartPoint> { start };
        ChartPoint p0 = start;
        foreach (var (c1, c2, end) in segments)
        {
            double length = Distance(p0, c1) + Distance(c1, c2) + Distance(c2, end);
            int steps = Math.Clamp((int)Math.Ceiling(length / StepLength), 1, 512);
            for (int i = 1; i <= steps; i++)
                points.Add(Cubic(p0, c1, c2, end, (double)i / steps));
            p0 = end;
        }
        return points;
    }

    private static ChartPoint Cubic(ChartPoint p0, ChartPoint c1, ChartPoint c2, ChartPoint p3, double t)
    {
        double u = 1 - t;
        double a = u * u * u, b = 3 * u * u * t, c = 3 * u * t * t, d = t * t * t;
        return new ChartPoint(
            a * p0.X + b * c1.X + c * c2.X + d * p3.X,
            a * p0.Y + b * c1.Y + c * c2.Y + d * p3.Y);
    }

    private static double Distance(ChartPoint a, ChartPoint b) => Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
}
