namespace xRate.Presentation.Windowing;

/// <summary>
/// Pure arithmetic of the main window height fitted to its content, without WinUI.
/// Width and top edge stay; the window grows downwards and moves up when its bottom would leave the work
/// area, never leaving it and never taller than it.
/// The list always takes its natural height; an expanded chart takes its preferred height, and when the whole
/// does not fit the work area the room is taken back in this order: chart at its minimum height, chart reduced to
/// its header, then (last resort) the list scrolls.
/// Heights come in logical pixels (<see cref="ContentFitInput"/>), the window and the work area in physical pixels.
/// </summary>
public static class ContentFitCalculator
{
    /// <summary>Height difference (physical pixels) under which the window is left as it is (no resize loop).</summary>
    public const int Tolerance = 1;

    /// <param name="content">Natural heights of the content (logical pixels).</param>
    /// <param name="window">Current window rectangle (physical pixels, outer frame).</param>
    /// <param name="workArea">Work area of the screen showing the window (physical pixels); empty: no bound.</param>
    /// <param name="scale">Scale factor of the window (DPI / 96).</param>
    /// <param name="frameHeight">Outer window height minus its client height (physical pixels, invisible borders).</param>
    /// <param name="minimumHeight">Minimum outer window height (physical pixels).</param>
    public static ContentFitResult Compute(
        ContentFitInput content,
        ScreenRect window,
        ScreenRect workArea,
        double scale,
        int frameHeight,
        int minimumHeight)
    {
        ArgumentNullException.ThrowIfNull(content);
        scale = double.IsFinite(scale) && scale > 0 ? scale : 1.0;
        frameHeight = Math.Max(0, frameHeight);
        int maxHeight = workArea.IsEmpty ? int.MaxValue : workArea.Height;

        double baseHeight = Positive(content.FixedHeight) + Positive(content.ListNaturalHeight);
        double compact = baseHeight + Positive(content.ChartCompactHeight);

        Candidate[] candidates = content.Chart switch
        {
            ChartFitState.Hidden => [new(baseHeight, ChartFitMode.Hidden)],
            ChartFitState.Collapsed => [new(compact, ChartFitMode.Collapsed)],
            _ =>
            [
                new(Expanded(baseHeight, content.ChartPreferredHeight, content), ChartFitMode.Preferred),
                new(Expanded(baseHeight, content.ChartMinimumHeight, content), ChartFitMode.Minimum),
                new(compact, ChartFitMode.HeaderOnly),
            ],
        };

        int height = maxHeight;
        var mode = candidates[^1].Mode;
        bool scrolls = true;
        foreach (var candidate in candidates)
        {
            int outer = ToPhysical(candidate.ClientHeight, scale) + frameHeight;
            if (outer > maxHeight) continue;
            height = outer;
            mode = candidate.Mode;
            scrolls = false;
            break;
        }

        height = Math.Min(Math.Max(height, Math.Max(0, minimumHeight)), maxHeight);

        int top = window.Y;
        if (!workArea.IsEmpty)
        {
            if (top + height > workArea.Bottom) top = workArea.Bottom - height;
            if (top < workArea.Y) top = workArea.Y;
        }

        return new ContentFitResult(new ScreenRect(window.X, top, window.Width, height), mode, scrolls);
    }

    /// <summary>True when <paramref name="target"/> differs from <paramref name="current"/> by more than <see cref="Tolerance"/>.</summary>
    public static bool IsSignificantChange(ScreenRect current, ScreenRect target) =>
        Math.Abs(current.Height - target.Height) > Tolerance || Math.Abs(current.Y - target.Y) > Tolerance;

    /// <summary>
    /// Minimum outer height of a window fitted to <paramref name="fittedHeight"/> (physical pixels): the window minimum,
    /// lowered to the fitted height when the content is shorter (one currency, chart collapsed: no empty space under the
    /// list, and manual resizing still stops where the content would no longer fit). Not fitted (0 or less): the window
    /// minimum.
    /// </summary>
    public static int ContentMinimum(int minimumHeight, int fittedHeight)
    {
        minimumHeight = Math.Max(0, minimumHeight);
        return fittedHeight > 0 ? Math.Min(minimumHeight, fittedHeight) : minimumHeight;
    }

    /// <summary>Expanded chart at <paramref name="chartHeight"/>; never under the client height that keeps it expanded.</summary>
    private static double Expanded(double baseHeight, double chartHeight, ContentFitInput content) =>
        Math.Max(baseHeight + Positive(chartHeight), Positive(content.ExpandedMinimumClientHeight));

    /// <summary>Logical → physical, rounded up (a pixel short would make the list scroll).</summary>
    private static int ToPhysical(double logical, double scale) => (int)Math.Ceiling(logical * scale - 0.001);

    private static double Positive(double value) => double.IsFinite(value) && value > 0 ? value : 0;

    private readonly record struct Candidate(double ClientHeight, ChartFitMode Mode);
}
