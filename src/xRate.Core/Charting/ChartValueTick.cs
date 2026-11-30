namespace xRate.Core.Charting;

/// <summary>Horizontal grid line of the Y axis.</summary>
/// <param name="Value">Rounded rate shown as label.</param>
/// <param name="Y">Vertical position in pixels.</param>
public readonly record struct ChartValueTick(double Value, double Y);
