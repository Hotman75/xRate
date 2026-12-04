using xRate.Core.History;

namespace xRate.Core.Charting;

/// <summary>
/// Low, high and average of a series (phase 7b §2.6, chart legend "Low 1.0712 · Mar 3", "High 1.0931 · Mar 21",
/// "Avg 1.0820"). Computed on the complete series, <b>before</b> <see cref="SeriesSampler.Downsample"/>.
/// </summary>
/// <param name="Min">Lowest point (earliest on a tie).</param>
/// <param name="Max">Highest point (earliest on a tie).</param>
/// <param name="Average">Average rate of the points.</param>
public sealed record SeriesStatistics(RatePoint Min, RatePoint Max, double Average)
{
    /// <summary>
    /// Statistics of <paramref name="points"/> (invalid rates ignored, dates sorted and one point per date like the
    /// chart, see <see cref="ChartGeometry.Build"/>); null when no valid point.
    /// </summary>
    public static SeriesStatistics? Of(IReadOnlyList<RatePoint> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        var data = SeriesSanitizer.CleanPoints(points);
        if (data.Count == 0) return null;

        RatePoint min = data[0], max = data[0];
        double sum = 0;
        foreach (var p in data)
        {
            if (p.Rate < min.Rate) min = p;
            if (p.Rate > max.Rate) max = p;
            sum += p.Rate;
        }
        return new SeriesStatistics(min, max, sum / data.Count);
    }
}
