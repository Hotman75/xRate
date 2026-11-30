namespace xRate.Core.History;

/// <summary>Extracts the points of a displayed range from a cached series.</summary>
internal static class HistorySlicer
{
    /// <summary>
    /// Points dated from <paramref name="from"/>, preceded by the last earlier point when no point falls
    /// exactly on <paramref name="from"/> (value carried over: monthly bucket, weekend, late publication).
    /// </summary>
    public static List<RatePoint> Slice(IReadOnlyList<HistoryPointDto> points, DateOnly from)
    {
        var result = new List<RatePoint>();
        HistoryPointDto? carry = null;
        foreach (var p in points)
        {
            if (p.Date < from)
            {
                carry = p;
                continue;
            }
            if (result.Count == 0 && carry is not null && p.Date > from)
                result.Add(new RatePoint(carry.Date, carry.Rate));
            result.Add(new RatePoint(p.Date, p.Rate));
        }
        if (result.Count == 0 && carry is not null) result.Add(new RatePoint(carry.Date, carry.Rate));
        return result;
    }
}
