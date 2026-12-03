namespace xRate.Presentation.Formatting;

/// <summary>Value label of a chart Y axis (Compare mode: "+2%", "0%", "-1.5%"), ready to display.</summary>
/// <param name="Text">Formatted value.</param>
/// <param name="Y">Vertical position in pixels (from <c>ChartValueTick.Y</c>).</param>
/// <param name="IsZero">True for the 0 % line (marked).</param>
public readonly record struct ChartValueLabel(string Text, double Y, bool IsZero);
