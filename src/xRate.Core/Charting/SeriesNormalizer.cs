using xRate.Core.History;

namespace xRate.Core.Charting;

/// <summary>
/// Turns a rate series into a change in percent from its first point of the window (Compare mode, phase 11 §3.4), so
/// pairs of very different scales share one Y axis. Pure code.
/// </summary>
public static class SeriesNormalizer
{
    /// <summary>
    /// Normalized points, sorted by date. Invalid points are dropped (<see cref="SeriesSanitizer"/>: NaN, infinite, ≤ 0,
    /// duplicate dates keep the last one).
    /// </summary>
    /// <param name="points">Series of one pair.</param>
    /// <param name="windowFrom">
    /// First date of the window, or null for the whole series. Points before it are dropped, except the last one (value
    /// carried over to the window start, as the history slices return it), which becomes the reference.
    /// </param>
    /// <returns>Empty when no valid point remains; otherwise the first point is at 0 %.</returns>
    public static List<NormalizedPoint> Normalize(IReadOnlyList<RatePoint> points, DateOnly? windowFrom = null)
    {
        ArgumentNullException.ThrowIfNull(points);
        var valid = SeriesSanitizer.Clean(points);

        int first = 0;
        if (windowFrom is { } from)
        {
            while (first + 1 < valid.Count && valid[first + 1].Point.Date <= from) first++;
        }

        var result = new List<NormalizedPoint>(Math.Max(0, valid.Count - first));
        if (first >= valid.Count) return result;

        double reference = valid[first].Point.Rate;
        for (int i = first; i < valid.Count; i++)
        {
            var (source, p) = valid[i];
            result.Add(new NormalizedPoint(source, p.Date, p.Rate, PercentChange(reference, p.Rate)));
        }
        return result;
    }

    /// <summary>(<paramref name="rate"/> / <paramref name="reference"/> − 1) × 100; both must be valid rates.</summary>
    public static double PercentChange(double reference, double rate) => (rate / reference - 1) * 100;
}
