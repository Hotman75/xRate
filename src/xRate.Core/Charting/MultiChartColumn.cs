namespace xRate.Core.Charting;

/// <summary>A date of the union of the Compare series and its X position (pointer and keyboard reading).</summary>
/// <param name="Date">Date present in at least one series.</param>
/// <param name="X">Horizontal position in pixels.</param>
public readonly record struct MultiChartColumn(DateOnly Date, double X);
