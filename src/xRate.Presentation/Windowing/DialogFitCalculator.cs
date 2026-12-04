namespace xRate.Presentation.Windowing;

/// <summary>
/// Pure arithmetic keeping a modal dialog (ContentDialog) whole inside the main window, without WinUI.
/// <see cref="RequiredClientHeight"/>: client height the window needs to show the dialog at its natural height with a
/// margin above and below (the host grows the window to it while the dialog is open, see
/// <see cref="EnsureClientHeight"/>). <see cref="ContentMaxHeight"/>: fallback when the window cannot grow enough (small
/// work area): the dialog content is capped so the dialog stays inside the window and its body scrolls.
/// Heights in logical pixels, except <see cref="EnsureClientHeight"/> (window and work area in physical pixels).
/// </summary>
public static class DialogFitCalculator
{
    /// <summary>Smallest content height kept by <see cref="ContentMaxHeight"/> (title and buttons stay usable).</summary>
    public const double MinimumContentHeight = 120;

    /// <summary>
    /// Client height (logical pixels) showing a dialog of natural height <paramref name="dialogHeight"/> with
    /// <paramref name="margin"/> above and below it; 0 when the dialog height is unknown.
    /// </summary>
    public static double RequiredClientHeight(double dialogHeight, double margin)
    {
        if (!double.IsFinite(dialogHeight) || dialogHeight <= 0) return 0;
        return dialogHeight + 2 * Positive(margin);
    }

    /// <summary>
    /// Largest content height (logical pixels) keeping the dialog inside a client area of
    /// <paramref name="clientHeight"/>: client minus the dialog chrome (<paramref name="chrome"/>: dialog height minus its
    /// content) and <paramref name="margin"/> above and below, never above <paramref name="designMaximum"/> nor under
    /// <see cref="MinimumContentHeight"/>. Unknown client height: <paramref name="designMaximum"/>.
    /// </summary>
    public static double ContentMaxHeight(double clientHeight, double chrome, double margin, double designMaximum)
    {
        double max = double.IsFinite(designMaximum) && designMaximum > 0 ? designMaximum : double.PositiveInfinity;
        if (!double.IsFinite(clientHeight) || clientHeight <= 0) return max;
        double available = clientHeight - Positive(chrome) - 2 * Positive(margin);
        return Math.Min(max, Math.Max(MinimumContentHeight, available));
    }

    /// <summary>
    /// Window grown (never shrunk) so its client area is at least <paramref name="clientHeight"/> logical pixels, keeping
    /// its width and top edge; moved up when its bottom would leave <paramref name="workArea"/>, never taller than it
    /// (empty work area: no bound). Same conventions as <see cref="ContentFitCalculator.Compute"/>.
    /// </summary>
    /// <param name="window">Current window rectangle (physical pixels, outer frame).</param>
    /// <param name="workArea">Work area of the screen showing the window (physical pixels); empty: no bound.</param>
    /// <param name="scale">Scale factor of the window (DPI / 96).</param>
    /// <param name="frameHeight">Outer window height minus its client height (physical pixels).</param>
    /// <param name="clientHeight">Minimum client height (logical pixels); 0 or less: the window is returned unchanged.</param>
    public static ScreenRect EnsureClientHeight(ScreenRect window, ScreenRect workArea, double scale, int frameHeight, double clientHeight)
    {
        if (!double.IsFinite(clientHeight) || clientHeight <= 0) return window;
        scale = double.IsFinite(scale) && scale > 0 ? scale : 1.0;
        int required = (int)Math.Ceiling(clientHeight * scale - 0.001) + Math.Max(0, frameHeight);
        if (required <= window.Height) return window;

        int height = workArea.IsEmpty ? required : Math.Max(window.Height, Math.Min(required, workArea.Height));
        int top = window.Y;
        if (!workArea.IsEmpty)
        {
            if (top + height > workArea.Bottom) top = workArea.Bottom - height;
            if (top < workArea.Y) top = workArea.Y;
        }
        return window with { Y = top, Height = height };
    }

    private static double Positive(double value) => double.IsFinite(value) && value > 0 ? value : 0;
}
