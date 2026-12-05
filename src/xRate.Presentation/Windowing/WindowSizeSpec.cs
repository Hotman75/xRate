namespace xRate.Presentation.Windowing;

/// <summary>Sizes of a window in logical pixels (96 dpi): default and minimum size.</summary>
public sealed record WindowSizeSpec(int DefaultWidth, int DefaultHeight, int MinWidth, int MinHeight)
{
    /// <summary>
    /// Main window: default 440x744, minimum 360x450 (480 -> 450, so that
    /// a window fitted to its content, with the chart collapsed and few rows, is not padded with empty space; 400 was too
    /// low: source + 2 rows + chart header + footer no longer fit, and the chart went out of the window). A fitted content
    /// shorter than that lowers it to its own height (<see cref="ContentFitCalculator.ContentMinimum"/>).
    /// </summary>
    public static WindowSizeSpec Main { get; } = new(440, 744, 360, 450);

    /// <summary>
    /// Compact window: fixed width 300; height depends on the number of currencies (<see cref="CompactLayout"/>),
    /// default 3 rows (186), minimum input + 1 row (118).
    /// </summary>
    public static WindowSizeSpec Compact { get; } = new(
        CompactLayout.Width, CompactLayout.HeightFor(CompactLayout.DefaultVisibleRows),
        CompactLayout.Width, CompactLayout.HeightFor(1));
}
