using xRate.Core.History;

namespace xRate.Core.Charting;

/// <summary>
/// Low, high and change of a series over its last <paramref name="Days"/> days (Details pane of the palette:
/// "Low 1.0712 · High 1.0931 · ▲ 0.42%"). Same cleaning and change rule as the chart and the favorites
/// (<see cref="SeriesStatistics"/>, <see cref="TrendCalculator.ComputeOverDays"/>).
/// </summary>
/// <param name="Days">Length of the window.</param>
/// <param name="Low">Lowest rate of the window.</param>
/// <param name="High">Highest rate of the window.</param>
/// <param name="Change">Change over the window; null with fewer than 2 valid points.</param>
public sealed record RateWindowStatistics(int Days, double Low, double High, Trend? Change)
{
    /// <summary>
    /// Statistics of the points dated from (last valid date − <paramref name="days"/>) to the last valid date; the
    /// change starts from the latest point on or before that limit, as <see cref="TrendCalculator.ComputeOverDays"/>.
    /// Null without any valid point.
    /// </summary>
    public static RateWindowStatistics? Of(IReadOnlyList<RatePoint> points, int days)
    {
        ArgumentNullException.ThrowIfNull(points);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(days);

        var data = SeriesSanitizer.CleanPoints(points);
        if (data.Count == 0) return null;

        DateOnly limit = data[^1].Date.AddDays(-days);
        var window = data.Where(p => p.Date >= limit).ToList();
        if (SeriesStatistics.Of(window) is not { } stats) return null;
        return new RateWindowStatistics(days, stats.Min.Rate, stats.Max.Rate, TrendCalculator.ComputeOverDays(data, days));
    }
}
