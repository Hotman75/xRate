namespace xRate.Core.Charting;

/// <summary>
/// Finds the date read by the pointer (hover) or the keyboard (arrow keys) on the Compare chart, and the value of every
/// series on that date. Moves over the union of the dates (<see cref="MultiChartLayout.Columns"/>).
/// </summary>
public static class MultiChartHitTester
{
    /// <summary>Column whose X is closest to <paramref name="x"/> (on a tie, the earlier one); null when the layout is empty.</summary>
    public static MultiChartHit? Nearest(MultiChartLayout layout, double x)
    {
        ArgumentNullException.ThrowIfNull(layout);
        var columns = layout.Columns;
        if (columns.Count == 0 || double.IsNaN(x)) return null;

        int lo = 0, hi = columns.Count - 1;
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (columns[mid].X < x) lo = mid + 1;
            else hi = mid;
        }
        // lo = first column with X >= x (or the last one).
        if (lo > 0 && x - columns[lo - 1].X <= columns[lo].X - x)
            lo--;
        return Hit(layout, lo);
    }

    /// <summary>Column at <paramref name="index"/>, clamped to the bounds (arrow keys: current ± 1); null when empty.</summary>
    public static MultiChartHit? At(MultiChartLayout layout, int index)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (layout.Columns.Count == 0) return null;
        return Hit(layout, Math.Clamp(index, 0, layout.Columns.Count - 1));
    }

    private static MultiChartHit Hit(MultiChartLayout layout, int index)
    {
        var column = layout.Columns[index];
        var readings = new MultiChartSample?[layout.Series.Count];
        for (int s = 0; s < readings.Length; s++)
            readings[s] = ReadingAt(layout.Series[s].Samples, column.Date);
        return new MultiChartHit(index, column.Date, column.X, readings);
    }

    /// <summary>Last sample dated on or before <paramref name="date"/>; null when the series starts later or is empty.</summary>
    internal static MultiChartSample? ReadingAt(IReadOnlyList<MultiChartSample> samples, DateOnly date)
    {
        int lo = 0, hi = samples.Count; // first sample with Date > date
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (samples[mid].Date <= date) lo = mid + 1;
            else hi = mid;
        }
        return lo == 0 ? null : samples[lo - 1];
    }
}
