namespace xRate.Presentation.Windowing;

/// <summary>
/// Natural heights of the main window content, in logical pixels (DIP), measured by the view for
/// <see cref="ContentFitCalculator"/> (docs/v2/RETOURS-TESTS.md §7 R1-R2).
/// </summary>
/// <param name="FixedHeight">Client height taken by everything but the list and the chart (title bar, source card,
/// context bar, rating prompt, paddings, footer).</param>
/// <param name="ListNaturalHeight">Currencies section with every row visible (header, card chrome, rows, notice line).</param>
/// <param name="Chart">Chart card state chosen by the user.</param>
/// <param name="ChartCompactHeight">Chart card reduced to its header (collapsed or header only), gap above included.</param>
/// <param name="ChartPreferredHeight">Expanded chart card at its preferred height, gap above included.</param>
/// <param name="ChartMinimumHeight">Expanded chart card at its minimum height, gap above included.</param>
/// <param name="ExpandedMinimumClientHeight">Client height under which an expanded chart shows its header only
/// (0: no such limit).</param>
public sealed record ContentFitInput(
    double FixedHeight,
    double ListNaturalHeight,
    ChartFitState Chart,
    double ChartCompactHeight,
    double ChartPreferredHeight,
    double ChartMinimumHeight,
    double ExpandedMinimumClientHeight = 0);
