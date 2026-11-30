namespace xRate.Presentation.Formatting;

/// <summary>Date label of the chart X axis, ready to display.</summary>
/// <param name="Text">Formatted date ("12 nov.", "nov.", "2025" depending on the range).</param>
/// <param name="X">Horizontal position in pixels (from <c>ChartDateTick.X</c>).</param>
public readonly record struct ChartAxisLabel(string Text, double X);
