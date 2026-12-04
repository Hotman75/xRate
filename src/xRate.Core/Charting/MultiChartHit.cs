namespace xRate.Core.Charting;

/// <summary>Result of a pointer / keyboard reading on the Compare chart: one date, one value per series.</summary>
/// <param name="ColumnIndex">Index in <see cref="MultiChartLayout.Columns"/>.</param>
/// <param name="Date">Date read.</param>
/// <param name="X">X of the vertical reading line.</param>
/// <param name="Readings">
/// Per series (same order as <see cref="MultiChartLayout.Series"/>): the point on that date or the last one before it
/// (value carried over: weekend, monthly bucket); null when the series starts later or is empty.
/// </param>
public sealed record MultiChartHit(int ColumnIndex, DateOnly Date, double X, IReadOnlyList<MultiChartSample?> Readings);
