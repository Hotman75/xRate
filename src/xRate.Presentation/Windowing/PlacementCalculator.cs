using xRate.Core.Settings;

namespace xRate.Presentation.Windowing;

/// <summary>
/// Pure calculation of the initial placement of a window (physical pixels), without a WinUI dependency.
/// Restores the saved placement if it still touches a screen (size clamped, window brought back
/// fully into the work area), otherwise centers the default size on the primary screen.
/// </summary>
public static class PlacementCalculator
{
    /// <summary>
    /// Placement to apply.
    /// </summary>
    /// <param name="saved">Saved placement (physical pixels) or null.</param>
    /// <param name="workAreas">Work areas of all screens (excluding the taskbar).</param>
    /// <param name="primaryWorkArea">Work area of the primary screen.</param>
    /// <param name="scale">Scale factor (dpi / 96) of the window, to convert <paramref name="spec"/>.</param>
    /// <param name="spec">Default and minimum sizes in logical pixels.</param>
    public static ScreenRect Compute(
        WindowPlacement? saved,
        IReadOnlyList<ScreenRect> workAreas,
        ScreenRect primaryWorkArea,
        double scale,
        WindowSizeSpec spec)
    {
        ArgumentNullException.ThrowIfNull(workAreas);
        ArgumentNullException.ThrowIfNull(spec);
        scale = NormalizeScale(scale);

        if (saved is not null && TryRestore(ScreenRect.FromPlacement(saved), workAreas, scale, spec, out var restored))
            return restored;

        return CenteredDefault(primaryWorkArea, scale, spec);
    }

    /// <summary>Default margin (logical pixels) of the top-right anchor.</summary>
    public const int DefaultMarginLogical = 16;

    /// <summary>
    /// Like <see cref="Compute(WindowPlacement?, IReadOnlyList{ScreenRect}, ScreenRect, double, WindowSizeSpec)"/>,
    /// but the default position follows <paramref name="anchor"/> (e.g. top-right for the compact window).
    /// </summary>
    /// <param name="anchor">Default position when the saved placement is absent or off screen.</param>
    /// <param name="marginLogical">Margin in logical pixels from the edges (<see cref="PlacementAnchor.TopRight"/> anchor).</param>
    public static ScreenRect Compute(
        WindowPlacement? saved,
        IReadOnlyList<ScreenRect> workAreas,
        ScreenRect primaryWorkArea,
        double scale,
        WindowSizeSpec spec,
        PlacementAnchor anchor,
        int marginLogical = DefaultMarginLogical)
    {
        ArgumentNullException.ThrowIfNull(workAreas);
        ArgumentNullException.ThrowIfNull(spec);
        scale = NormalizeScale(scale);

        if (saved is not null && TryRestore(ScreenRect.FromPlacement(saved), workAreas, scale, spec, out var restored))
            return restored;

        return AnchoredDefault(primaryWorkArea, scale, spec, anchor, marginLogical);
    }

    /// <summary>
    /// Default size (clamped to the work area) placed according to <paramref name="anchor"/> in <paramref name="workArea"/>.
    /// The margin is reduced if the window does not fit with it.
    /// </summary>
    public static ScreenRect AnchoredDefault(
        ScreenRect workArea,
        double scale,
        WindowSizeSpec spec,
        PlacementAnchor anchor,
        int marginLogical = DefaultMarginLogical)
    {
        var centered = CenteredDefault(workArea, scale, spec);
        if (anchor == PlacementAnchor.Center || workArea.IsEmpty) return centered;

        int margin = Scale(Math.Max(0, marginLogical), NormalizeScale(scale));
        int marginX = Math.Min(margin, (workArea.Width - centered.Width) / 2);
        int marginY = Math.Min(margin, (workArea.Height - centered.Height) / 2);
        return new ScreenRect(
            workArea.Right - marginX - centered.Width,
            workArea.Y + marginY,
            centered.Width,
            centered.Height);
    }

    /// <summary>
    /// Reframes a saved placement: brought fully onto the screen it touches the most (size clamped),
    /// or null if it no longer touches any screen.
    /// </summary>
    public static ScreenRect? Restore(WindowPlacement saved, IReadOnlyList<ScreenRect> workAreas, double scale, WindowSizeSpec spec)
    {
        ArgumentNullException.ThrowIfNull(saved);
        ArgumentNullException.ThrowIfNull(workAreas);
        ArgumentNullException.ThrowIfNull(spec);
        return TryRestore(ScreenRect.FromPlacement(saved), workAreas, NormalizeScale(scale), spec, out var result)
            ? result
            : null;
    }

    /// <summary>Default size (clamped to the work area), centered in <paramref name="workArea"/>.</summary>
    public static ScreenRect CenteredDefault(ScreenRect workArea, double scale, WindowSizeSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);
        scale = NormalizeScale(scale);

        int width = Scale(spec.DefaultWidth, scale);
        int height = Scale(spec.DefaultHeight, scale);
        if (workArea.IsEmpty) return new ScreenRect(0, 0, width, height);

        width = Math.Min(width, workArea.Width);
        height = Math.Min(height, workArea.Height);
        return new ScreenRect(
            workArea.X + (workArea.Width - width) / 2,
            workArea.Y + (workArea.Height - height) / 2,
            width,
            height);
    }

    /// <summary>Minimum size in physical pixels for <paramref name="scale"/>.</summary>
    public static (int Width, int Height) MinimumSize(double scale, WindowSizeSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);
        scale = NormalizeScale(scale);
        return (Scale(spec.MinWidth, scale), Scale(spec.MinHeight, scale));
    }

    private static bool TryRestore(
        ScreenRect saved,
        IReadOnlyList<ScreenRect> workAreas,
        double scale,
        WindowSizeSpec spec,
        out ScreenRect result)
    {
        result = default;
        if (saved.IsEmpty) return false;

        // Screen containing the largest part of the window; none -> unplugged screen.
        ScreenRect target = default;
        long best = 0;
        foreach (var area in workAreas)
        {
            if (area.IsEmpty) continue;
            long overlap = saved.IntersectionArea(area);
            if (overlap > best)
            {
                best = overlap;
                target = area;
            }
        }
        if (best == 0) return false;

        var (minWidth, minHeight) = MinimumSize(scale, spec);
        int width = Clamp(saved.Width, minWidth, target.Width);
        int height = Clamp(saved.Height, minHeight, target.Height);
        int x = Math.Clamp(saved.X, target.X, target.Right - width);
        int y = Math.Clamp(saved.Y, target.Y, target.Bottom - height);

        result = new ScreenRect(x, y, width, height);
        return true;
    }

    /// <summary>Clamps <paramref name="value"/>; the maximum (screen size) wins over the minimum.</summary>
    private static int Clamp(int value, int min, int max) => Math.Min(Math.Max(value, min), max);

    private static int Scale(int logical, double scale) => (int)Math.Round(logical * scale, MidpointRounding.AwayFromZero);

    private static double NormalizeScale(double scale) =>
        double.IsFinite(scale) && scale > 0 ? scale : 1.0;
}
