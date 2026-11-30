using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;

namespace xRate.App.Helpers;

public static class AccessibilityHelper
{
    /// <summary>Asks screen readers to announce an element marked with AutomationProperties.LiveSetting.</summary>
    public static void AnnounceLiveRegion(UIElement element)
    {
        var peer = FrameworkElementAutomationPeer.FromElement(element)
            ?? FrameworkElementAutomationPeer.CreatePeerForElement(element);
        peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
}
