namespace xRate.Core.Charting;

/// <summary>Result of a hover / keyboard reading on the chart.</summary>
/// <param name="Index">Index in <see cref="ChartLayout.Samples"/>.</param>
/// <param name="Sample">Data point read (source index, date, rate, position).</param>
public readonly record struct ChartHit(int Index, ChartSample Sample);
