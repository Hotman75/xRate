namespace xRate.Core.Charting;

/// <summary>Date label of the X axis, snapped to an existing data point.</summary>
/// <param name="Date">Date of the data point.</param>
/// <param name="X">Horizontal position in pixels.</param>
public readonly record struct ChartDateTick(DateOnly Date, double X);
