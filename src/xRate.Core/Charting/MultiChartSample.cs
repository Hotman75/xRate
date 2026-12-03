namespace xRate.Core.Charting;

/// <summary>One point of a Compare series and its projected position.</summary>
/// <param name="SourceIndex">Index of the point in the series given to <see cref="MultiChartGeometry.Build"/>.</param>
/// <param name="Date">Date of the point.</param>
/// <param name="Rate">Rate of the point.</param>
/// <param name="Percent">Change from the first point of the series in the window, in percent.</param>
/// <param name="Position">Projected position (pixels, Y pointing down).</param>
public readonly record struct MultiChartSample(int SourceIndex, DateOnly Date, double Rate, double Percent, ChartPoint Position);
