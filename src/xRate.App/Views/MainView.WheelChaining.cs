using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace xRate.App.Views;

/// <summary>
/// Mouse wheel chaining from the inner scrolling areas (favorites list, Compare chips) to the scrolling body: once the
/// inner area is at its top or bottom, the wheel keeps going and scrolls <see cref="BodyScroller"/>, so the chart
/// under the list comes into view (and the top of the body when scrolling back up). WinUI does not chain the
/// mouse wheel by itself: the inner ScrollViewer marks the event handled even at its limit.
/// </summary>
public sealed partial class MainView
{
    /// <summary>Body scroll per wheel notch (120 delta units), in logical pixels: close to the native ScrollViewer step.</summary>
    private const double WheelNotchPixels = 48;

    /// <summary>Offset tolerance (DPI rounding) for "at the top / bottom".</summary>
    private const double EdgeTolerance = 0.5;

    private void InitializeWheelChaining() =>
        BodyScroller.AddHandler(PointerWheelChangedEvent, new PointerEventHandler(OnBodyPointerWheelChanged), handledEventsToo: true);

    private void OnBodyPointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        // Not handled: the body ScrollViewer scrolls by itself (plain area, plot without Ctrl).
        if (!e.Handled || e.Pointer.PointerDeviceType != PointerDeviceType.Mouse || BodyScroller.ScrollableHeight <= 0) return;

        var point = e.GetCurrentPoint(BodyScroller).Properties;
        if (point.IsHorizontalMouseWheel || e.KeyModifiers != Windows.System.VirtualKeyModifiers.None) return;
        int delta = point.MouseWheelDelta;
        if (delta == 0) return;

        ScrollViewer? inner = InnerScrollViewer(e.OriginalSource as DependencyObject);
        if (inner is null) return;

        bool up = delta > 0;
        bool atEdge = up
            ? inner.VerticalOffset <= EdgeTolerance
            : inner.VerticalOffset >= inner.ScrollableHeight - EdgeTolerance;
        if (!atEdge) return;

        double target = BodyScroller.VerticalOffset - delta / 120.0 * WheelNotchPixels;
        target = System.Math.Clamp(target, 0, BodyScroller.ScrollableHeight);
        if (System.Math.Abs(target - BodyScroller.VerticalOffset) < EdgeTolerance) return;
        BodyScroller.ChangeView(null, target, null, disableAnimation: true);
    }

    /// <summary>Nearest ScrollViewer between the wheel source and the body scroller; null when there is none.</summary>
    private ScrollViewer? InnerScrollViewer(DependencyObject? source)
    {
        for (DependencyObject? node = source; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (ReferenceEquals(node, BodyScroller)) return null;
            if (node is ScrollViewer viewer) return viewer;
        }
        return null;
    }
}
