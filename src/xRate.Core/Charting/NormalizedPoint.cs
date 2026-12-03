namespace xRate.Core.Charting;

/// <summary>Point of a series normalized in percent (Compare mode).</summary>
/// <param name="SourceIndex">Index of the point in the list given to <see cref="SeriesNormalizer.Normalize"/>.</param>
/// <param name="Date">Date of the point.</param>
/// <param name="Rate">Rate of the point (shown in the chips at the reading).</param>
/// <param name="Percent">Change from the first point of the window, in percent (0 for the first point).</param>
public readonly record struct NormalizedPoint(int SourceIndex, DateOnly Date, double Rate, double Percent);
