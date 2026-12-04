using System;
using System.Collections.Generic;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace xRate.App.Services;

/// <summary>
/// Points the single <see cref="LiveRegionAnnouncer"/> at the live region of the window that was activated last
/// (main or compact), so the Narrator reads announcements in the window in use. UI thread only.
/// </summary>
public sealed class AnnouncerTargetSwitcher : IDisposable
{
    private readonly LiveRegionAnnouncer _announcer;
    private readonly Dictionary<Window, TextBlock> _regions = [];
    private bool _disposed;

    public AnnouncerTargetSwitcher(LiveRegionAnnouncer announcer)
    {
        _announcer = announcer ?? throw new ArgumentNullException(nameof(announcer));
    }

    /// <summary>
    /// Invisible live region (1×1, transparent, out of the tab order) to add to a window that has none.
    /// </summary>
    public static TextBlock CreateLiveRegion(string automationId)
    {
        var text = new TextBlock
        {
            Width = 1,
            Height = 1,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            IsHitTestVisible = false,
            Opacity = 0,
        };
        AutomationProperties.SetAutomationId(text, automationId);
        AutomationProperties.SetLiveSetting(text, AutomationLiveSetting.Polite);
        return text;
    }

    /// <summary>Follows the activation of <paramref name="window"/>, whose live region is <paramref name="region"/>.</summary>
    public void Track(Window window, TextBlock region)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(region);
        if (_disposed || _regions.ContainsKey(window)) return;
        _regions[window] = region;
        window.Activated += OnWindowActivated;
        window.Closed += OnWindowClosed;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        foreach (var window in _regions.Keys)
        {
            window.Activated -= OnWindowActivated;
            window.Closed -= OnWindowClosed;
        }
        _regions.Clear();
    }

    private void OnWindowActivated(object sender, WindowActivatedEventArgs args)
    {
        if (_disposed || args.WindowActivationState == WindowActivationState.Deactivated) return;
        if (sender is Window window && _regions.TryGetValue(window, out var region)) _announcer.Attach(region);
    }

    private void OnWindowClosed(object sender, WindowEventArgs args)
    {
        if (sender is not Window window || !_regions.Remove(window)) return;
        window.Activated -= OnWindowActivated;
        window.Closed -= OnWindowClosed;
        // Windows close only at exit: the announcer is detached there (MainView.OnUnloaded, WindowCoordinator).
    }
}
