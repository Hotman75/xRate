using CoreWidgetSize = xRate.Core.Widgets.WidgetSize;
using HostWidgetSize = Microsoft.Windows.Widgets.WidgetSize;

namespace xRate.App.Widgets;

/// <summary>Maps the Widgets host size (small / medium / large) to the size of the xRate card.</summary>
internal static class WidgetSizeMapper
{
    /// <summary>Card size for <paramref name="size"/>; unknown values fall back to medium.</summary>
    public static CoreWidgetSize ToCard(HostWidgetSize size) => size switch
    {
        HostWidgetSize.Small => CoreWidgetSize.Small,
        HostWidgetSize.Large => CoreWidgetSize.Large,
        _ => CoreWidgetSize.Medium
    };
}
