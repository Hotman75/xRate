using System;
using Windows.UI.ViewManagement;

namespace xRate.App.Controls;

/// <summary>
/// Single listener of Windows contrast themes for controls built in code: switching a contrast theme on or off
/// does not always raise <see cref="Microsoft.UI.Xaml.FrameworkElement.ActualThemeChanged"/>. One shared
/// <see cref="AccessibilitySettings"/> (kept alive here, otherwise its event stops) instead of one per element,
/// created lazily on the first subscription; if it cannot be created the watch is silently off (no exception).
/// <see cref="Changed"/> may be raised on a background thread: subscribers dispatch to their own thread, and
/// unsubscribe when unloaded (static event).
/// </summary>
internal static class HighContrastWatcher
{
    private static readonly object s_gate = new();
    private static AccessibilitySettings? s_settings;
    private static bool s_started;
    private static EventHandler? s_changed;

    /// <summary>Contrast theme switched on or off (any thread). Never raised if the watch could not start.</summary>
    public static event EventHandler? Changed
    {
        add
        {
            lock (s_gate)
            {
                EnsureStarted();
                s_changed += value;
            }
        }
        remove
        {
            lock (s_gate) s_changed -= value;
        }
    }

    /// <summary>Whether a Windows contrast theme is on (false if the watch could not start).</summary>
    public static bool IsOn
    {
        get
        {
            lock (s_gate) EnsureStarted();
            try { return s_settings?.HighContrast ?? false; }
            catch (Exception) { return false; }
        }
    }

    /// <summary>One attempt only; called under <see cref="s_gate"/>.</summary>
    private static void EnsureStarted()
    {
        if (s_started) return;
        s_started = true;
        try
        {
            var settings = new AccessibilitySettings();
            settings.HighContrastChanged += OnHighContrastChanged;
            s_settings = settings;
        }
        catch (Exception)
        {
            s_settings = null; // watch off: rings still follow ActualThemeChanged
        }
    }

    private static void OnHighContrastChanged(AccessibilitySettings sender, object args)
    {
        EventHandler? handlers;
        lock (s_gate) handlers = s_changed;
        handlers?.Invoke(null, EventArgs.Empty);
    }
}
