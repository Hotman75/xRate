namespace xRate.Core.Charting;

/// <summary>Cubic smoothing identical to <c>smoothPath</c> in docs/maquettes/src/lib.js and the validated prototype.</summary>
internal static class BezierSmoother
{
    /// <summary>Smoothing factor of the mockups.</summary>
    public const double Smoothing = 0.18;

    /// <summary>One cubic segment per pair of consecutive points, starting at <c>points[0]</c>.</summary>
    public static List<(ChartPoint C1, ChartPoint C2, ChartPoint End)> Smooth(IReadOnlyList<ChartPoint> points)
    {
        var segments = new List<(ChartPoint, ChartPoint, ChartPoint)>(Math.Max(0, points.Count - 1));
        for (int i = 0; i < points.Count - 1; i++)
        {
            ChartPoint p0 = i > 0 ? points[i - 1] : points[i], p1 = points[i], p2 = points[i + 1];
            ChartPoint p3 = i + 2 < points.Count ? points[i + 2] : p2;
            segments.Add((
                new ChartPoint(p1.X + (p2.X - p0.X) * Smoothing, p1.Y + (p2.Y - p0.Y) * Smoothing),
                new ChartPoint(p2.X - (p3.X - p1.X) * Smoothing, p2.Y - (p3.Y - p1.Y) * Smoothing),
                p2));
        }
        return segments;
    }
}
