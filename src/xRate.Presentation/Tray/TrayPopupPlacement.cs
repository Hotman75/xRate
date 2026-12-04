using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Tray;

/// <summary>
/// Position of the quick convert window next to the tray icon (phase 7b §2.4), for the 4 taskbar edges. Pure.
/// <list type="bullet">
/// <item>Taskbar edge: the side where the work area is smaller than the monitor; an auto-hidden taskbar (work area =
/// monitor) gives the edge closest to the icon.</item>
/// <item>The window sits against the work area, <c>margin</c> pixels away, centered on the icon along the taskbar,
/// and always stays inside the work area.</item>
/// </list>
/// All values are physical pixels (the caller scales the window size and margin by the monitor DPI).
/// </summary>
public static class TrayPopupPlacement
{
    /// <summary>Default gap between the window and the taskbar, at 100 % scale.</summary>
    public const int DefaultMargin = 12;

    /// <summary>Edge holding the taskbar.</summary>
    public static TrayEdge EdgeOf(ScreenRect monitor, ScreenRect workArea, ScreenPoint anchor)
    {
        if (workArea.Bottom < monitor.Bottom) return TrayEdge.Bottom;
        if (workArea.Top > monitor.Top) return TrayEdge.Top;
        if (workArea.Left > monitor.Left) return TrayEdge.Left;
        if (workArea.Right < monitor.Right) return TrayEdge.Right;

        // Auto-hidden taskbar: the closest edge to the icon (bottom on a tie, the Windows default).
        int bottom = monitor.Bottom - anchor.Y;
        int top = anchor.Y - monitor.Top;
        int left = anchor.X - monitor.Left;
        int right = monitor.Right - anchor.X;
        int min = Math.Min(Math.Min(bottom, top), Math.Min(left, right));
        if (min == bottom) return TrayEdge.Bottom;
        if (min == top) return TrayEdge.Top;
        return min == left ? TrayEdge.Left : TrayEdge.Right;
    }

    /// <summary>Top-left corner of a window of <paramref name="width"/> × <paramref name="height"/>.</summary>
    /// <param name="anchor">Tray icon position (cursor position at the click).</param>
    /// <param name="width">Window width.</param>
    /// <param name="height">Window height.</param>
    /// <param name="monitor">Bounds of the monitor of the icon.</param>
    /// <param name="workArea">Work area of that monitor (without the taskbar).</param>
    /// <param name="margin">Gap to the taskbar and to the work area edges.</param>
    public static ScreenPoint Place(ScreenPoint anchor, int width, int height, ScreenRect monitor, ScreenRect workArea, int margin = DefaultMargin)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(width);
        ArgumentOutOfRangeException.ThrowIfNegative(height);
        ArgumentOutOfRangeException.ThrowIfNegative(margin);

        TrayEdge edge = EdgeOf(monitor, workArea, anchor);
        int x, y;
        switch (edge)
        {
            case TrayEdge.Top:
                x = anchor.X - (width / 2);
                y = workArea.Top + margin;
                break;
            case TrayEdge.Left:
                x = workArea.Left + margin;
                y = anchor.Y - (height / 2);
                break;
            case TrayEdge.Right:
                x = workArea.Right - width - margin;
                y = anchor.Y - (height / 2);
                break;
            default:
                x = anchor.X - (width / 2);
                y = workArea.Bottom - height - margin;
                break;
        }

        return new ScreenPoint(Clamp(x, workArea.Left, workArea.Right - width, margin), Clamp(y, workArea.Top, workArea.Bottom - height, margin));
    }

    /// <summary>Keeps <paramref name="value"/> within [min + margin, max − margin]; a window larger than the area sticks to min.</summary>
    private static int Clamp(int value, int min, int max, int margin)
    {
        int low = min + margin;
        int high = max - margin;
        if (high >= low) return Math.Clamp(value, low, high);
        // No room for the margins: inside the area without them, else against its start.
        return max < min ? min : Math.Clamp(value, min, max);
    }
}
