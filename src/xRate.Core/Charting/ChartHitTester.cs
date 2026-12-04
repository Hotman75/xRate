namespace xRate.Core.Charting;

/// <summary>Finds the data point read by the pointer (hover) or the keyboard (arrow keys).</summary>
public static class ChartHitTester
{
    /// <summary>Sample whose X is closest to <paramref name="x"/> (on a tie, the earlier one); null when the layout is empty.</summary>
    public static ChartHit? Nearest(ChartLayout layout, double x)
    {
        ArgumentNullException.ThrowIfNull(layout);
        var samples = layout.Samples;
        if (samples.Count == 0 || double.IsNaN(x)) return null;

        int lo = 0, hi = samples.Count - 1;
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (samples[mid].Position.X < x) lo = mid + 1;
            else hi = mid;
        }
        // lo = first sample with X >= x (or the last one).
        if (lo > 0 && x - samples[lo - 1].Position.X <= samples[lo].Position.X - x)
            lo--;
        return new ChartHit(lo, samples[lo]);
    }

    /// <summary>Sample at <paramref name="index"/>, clamped to the series bounds (arrow keys: current ± 1); null when empty.</summary>
    public static ChartHit? At(ChartLayout layout, int index)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (layout.Samples.Count == 0) return null;
        int i = Math.Clamp(index, 0, layout.Samples.Count - 1);
        return new ChartHit(i, layout.Samples[i]);
    }
}
