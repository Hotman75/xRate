using xRate.Core.History;

namespace xRate.Core.Charting;

/// <summary>Keeps only drawable points: finite rates &gt; 0, sorted by date, one point per date (the last one wins).</summary>
internal static class SeriesSanitizer
{
    public static bool IsValid(double rate) => double.IsFinite(rate) && rate > 0;

    /// <summary>Valid points with their index in <paramref name="points"/>.</summary>
    public static List<(int SourceIndex, RatePoint Point)> Clean(IReadOnlyList<RatePoint> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        var valid = new List<(int SourceIndex, RatePoint Point)>(points.Count);
        bool sorted = true;
        for (int i = 0; i < points.Count; i++)
        {
            var p = points[i];
            if (!IsValid(p.Rate)) continue;
            if (valid.Count > 0 && p.Date < valid[^1].Point.Date) sorted = false;
            valid.Add((i, p));
        }
        if (!sorted)
            valid = [.. valid.OrderBy(v => v.Point.Date).ThenBy(v => v.SourceIndex)];

        // Same date twice: keep the last occurrence.
        var unique = new List<(int SourceIndex, RatePoint Point)>(valid.Count);
        foreach (var v in valid)
        {
            if (unique.Count > 0 && unique[^1].Point.Date == v.Point.Date) unique[^1] = v;
            else unique.Add(v);
        }
        return unique;
    }

    /// <summary>Valid points only.</summary>
    public static List<RatePoint> CleanPoints(IReadOnlyList<RatePoint> points) =>
        Clean(points).ConvertAll(v => v.Point);
}
