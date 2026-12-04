namespace xRate.Core.Charting;

/// <summary>Picks 5 evenly spaced dates (in time, not in index) snapped to existing samples, for the X axis.</summary>
internal static class DateTickPicker
{
    public const int TickCount = 5;

    /// <summary>Indices in <paramref name="samples"/> (sorted by date) of the axis labels, ascending and distinct.</summary>
    public static List<int> Pick(IReadOnlyList<ChartSample> samples)
    {
        var indices = new List<int>(TickCount);
        if (samples.Count == 0) return indices;
        if (samples.Count <= TickCount)
        {
            for (int i = 0; i < samples.Count; i++) indices.Add(i);
            return indices;
        }

        int firstDay = samples[0].Date.DayNumber;
        double span = samples[^1].Date.DayNumber - firstDay;
        for (int k = 0; k < TickCount; k++)
        {
            double target = firstDay + k * span / (TickCount - 1);
            int index = NearestByDay(samples, target);
            if (indices.Count == 0 || indices[^1] != index) indices.Add(index);
        }
        return indices;
    }

    /// <summary>Sample closest to <paramref name="day"/>; on a tie, the earlier one.</summary>
    private static int NearestByDay(IReadOnlyList<ChartSample> samples, double day)
    {
        int lo = 0, hi = samples.Count - 1;
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (samples[mid].Date.DayNumber < day) lo = mid + 1;
            else hi = mid;
        }
        // lo = first sample with day >= target.
        if (lo > 0 && day - samples[lo - 1].Date.DayNumber <= samples[lo].Date.DayNumber - day)
            return lo - 1;
        return lo;
    }
}
