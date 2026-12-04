namespace xRate.Core.Charting;

/// <summary>Everything a view needs to draw the Compare chart: one stroke per series, % axis with the 0 line, dates.</summary>
/// <param name="Width">Width of the drawing surface.</param>
/// <param name="Height">Height of the drawing surface.</param>
/// <param name="Series">One entry per input series, same order (empty entries for series without data).</param>
/// <param name="Columns">Union of the dates of all series, ascending, with their X (reading).</param>
/// <param name="ValueLow">Percent at the bottom of the plot area (≤ 0).</param>
/// <param name="ValueHigh">Percent at the top of the plot area (≥ 0).</param>
/// <param name="ZeroY">Y of the 0 % line (marked).</param>
/// <param name="ValueTicks">3-4 rounded percents for the Y grid, ascending.</param>
/// <param name="ValueTickDecimals">Decimals needed to display <paramref name="ValueTicks"/>.</param>
/// <param name="DateTicks">4-5 dates for the X axis, snapped to <paramref name="Columns"/>.</param>
public sealed record MultiChartLayout(
    double Width,
    double Height,
    IReadOnlyList<MultiChartSeries> Series,
    IReadOnlyList<MultiChartColumn> Columns,
    double ValueLow,
    double ValueHigh,
    double ZeroY,
    IReadOnlyList<ChartValueTick> ValueTicks,
    int ValueTickDecimals,
    IReadOnlyList<ChartDateTick> DateTicks)
{
    /// <summary>True when there is nothing to draw (no valid point in any series, or no room).</summary>
    public bool IsEmpty => Columns.Count == 0;

    /// <summary>Layout without data: <paramref name="seriesCount"/> empty series.</summary>
    public static MultiChartLayout Empty(double width, double height, int seriesCount = 0)
    {
        var series = new MultiChartSeries[Math.Max(0, seriesCount)];
        for (int i = 0; i < series.Length; i++) series[i] = MultiChartSeries.Empty(i);
        return new(width, height, series, [], 0, 0, height, [], 0, []);
    }
}
