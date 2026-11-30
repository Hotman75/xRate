namespace xRate.Core.Charting;

/// <summary>One valid data point of the series and its projected position.</summary>
/// <param name="SourceIndex">Index of the point in the list given to <see cref="ChartGeometry.Build"/>.</param>
/// <param name="Date">Date of the point.</param>
/// <param name="Rate">Rate of the point.</param>
/// <param name="Position">Projected position (pixels, Y pointing down).</param>
public readonly record struct ChartSample(int SourceIndex, DateOnly Date, double Rate, ChartPoint Position);
