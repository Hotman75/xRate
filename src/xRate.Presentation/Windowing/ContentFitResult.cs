namespace xRate.Presentation.Windowing;

/// <summary>Window fitted to its content by <see cref="ContentFitCalculator"/>.</summary>
/// <param name="Window">New window rectangle (physical pixels): same X and width, new top and height.</param>
/// <param name="ChartMode">How the chart card is shown at that height.</param>
/// <param name="ListScrolls">True: even the smallest layout does not fit the work area, the list scrolls (R2, step 3).</param>
public readonly record struct ContentFitResult(ScreenRect Window, ChartFitMode ChartMode, bool ListScrolls);
