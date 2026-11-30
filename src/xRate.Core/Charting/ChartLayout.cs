namespace xRate.Core.Charting;

/// <summary>Everything a view needs to draw a chart: curve, area, ticks and hit-testing samples.</summary>
/// <param name="Width">Width of the drawing surface.</param>
/// <param name="Height">Height of the drawing surface.</param>
/// <param name="Path">Smoothed curve (line and Bézier segments) with the data min/max.</param>
/// <param name="Samples">Valid data points sorted by date, with their positions (hover and keyboard reading).</param>
/// <param name="BaselineY">Bottom of the filled area (the gradient closes down to this Y).</param>
/// <param name="ValueLow">Rate at the bottom of the plot area (min minus the value margin).</param>
/// <param name="ValueHigh">Rate at the top of the plot area (max plus the value margin).</param>
/// <param name="ValueTicks">3-4 rounded rates for the Y grid, ascending.</param>
/// <param name="ValueTickDecimals">Decimals needed to display <paramref name="ValueTicks"/>.</param>
/// <param name="DateTicks">4-5 dates for the X axis (fewer when the series has fewer points).</param>
public sealed record ChartLayout(
    double Width,
    double Height,
    ChartPath Path,
    IReadOnlyList<ChartSample> Samples,
    double BaselineY,
    double ValueLow,
    double ValueHigh,
    IReadOnlyList<ChartValueTick> ValueTicks,
    int ValueTickDecimals,
    IReadOnlyList<ChartDateTick> DateTicks)
{
    /// <summary>True when there is nothing to draw (no valid point or no room).</summary>
    public bool IsEmpty => Samples.Count == 0;

    /// <summary>Points closing the filled area after the curve: bottom-right then bottom-left (then close the figure).</summary>
    public IReadOnlyList<ChartPoint> AreaClosing => Path.Line.Count == 0
        ? []
        : [new ChartPoint(Path.Line[^1].X, BaselineY), new ChartPoint(Path.Line[0].X, BaselineY)];

    /// <summary>Layout without data.</summary>
    public static ChartLayout Empty(double width, double height) => new(
        width, height, new ChartPath([], [], 0, 0), [], height, 0, 0, [], 0, []);
}
