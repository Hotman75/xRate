using System;
using Microsoft.UI.Xaml.Controls;
using xRate.App.Helpers;
using xRate.Presentation.Abstractions;

namespace xRate.App.Services;

/// <summary>
/// <see cref="IAnnouncer"/> through a live region: the message is written to a TextBlock
/// (AutomationProperties.LiveSetting defined in the XAML, ideally invisible on screen) then
/// <see cref="AccessibilityHelper.AnnounceLiveRegion"/> notifies Narrator.
/// The target is attached by the window; without a target, announcements are ignored. UI thread only.
/// </summary>
public sealed class LiveRegionAnnouncer : IAnnouncer
{
    private TextBlock? _target;

    /// <summary>Live region used for announcements (null to detach).</summary>
    public void Attach(TextBlock? target) => _target = target;

    public void Announce(string message)
    {
        if (string.IsNullOrWhiteSpace(message) || _target is null) return;

        // Same text twice in a row: clear first so the announcement is repeated.
        if (string.Equals(_target.Text, message, StringComparison.Ordinal))
            _target.Text = string.Empty;

        _target.Text = message;
        AccessibilityHelper.AnnounceLiveRegion(_target);
    }
}
