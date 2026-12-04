using System;
using System.Collections.Generic;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using xRate.Core.Settings;

namespace xRate.App.Appearance;

/// <summary>
/// Light/dark theme shared by all registered windows, and switch between the
/// brand accent (Themes/BrandAccent.xaml) and the Windows accent.
/// Must be used on the UI thread.
/// </summary>
public sealed class AppearanceService
{
    /// <summary>Source of the brand accent dictionary, to be merged last in App.xaml.</summary>
    public static readonly Uri BrandAccentSource = new("ms-appx:///Themes/BrandAccent.xaml");

    private readonly List<Window> _windows = [];
    private ResourceDictionary? _brandDictionary;

    /// <summary>Requested theme (System = follows Windows).</summary>
    public AppTheme Theme { get; private set; } = AppTheme.System;

    /// <summary>True when the Windows accent replaces the brand blue.</summary>
    public bool UseWindowsAccent { get; private set; }

    /// <summary>Raised after each <see cref="Apply"/> that changes something.</summary>
    public event EventHandler? Changed;

    /// <summary>
    /// Registers a window: applies the current theme to it (content + caption buttons)
    /// and removes it automatically when it closes. Call once <see cref="Window.Content"/> is set.
    /// </summary>
    public void Register(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (_windows.Contains(window)) return;

        _windows.Add(window);
        window.Closed += OnWindowClosed;
        ApplyTo(window);
    }

    /// <summary>Removes a registered window (its host is released before it closes); no effect if it is not registered.</summary>
    public void Unregister(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (!_windows.Remove(window)) return;
        window.Closed -= OnWindowClosed;
    }

    /// <summary>Applies the theme and the accent choice to all registered windows.</summary>
    public void Apply(AppTheme theme, bool useWindowsAccent)
    {
        bool themeChanged = theme != Theme;
        bool accentChanged = useWindowsAccent != UseWindowsAccent || _brandDictionary is null;

        Theme = theme;
        if (accentChanged) SetBrandAccent(!useWindowsAccent);
        UseWindowsAccent = useWindowsAccent;

        foreach (var window in _windows.ToArray())
        {
            if (accentChanged) ForceThemeResourceRefresh(window);
            ApplyTo(window);
        }

        if (themeChanged || accentChanged) Changed?.Invoke(this, EventArgs.Empty);
    }

    private void OnWindowClosed(object sender, WindowEventArgs args)
    {
        if (sender is Window window)
        {
            window.Closed -= OnWindowClosed;
            _windows.Remove(window);
        }
    }

    /// <summary>Adds (brand) or removes (Windows accent) the BrandAccent.xaml dictionary.</summary>
    private void SetBrandAccent(bool useBrand)
    {
        var merged = Application.Current.Resources.MergedDictionaries;
        _brandDictionary ??= FindBrandDictionary(merged) ?? new ResourceDictionary { Source = BrandAccentSource };

        bool present = merged.Contains(_brandDictionary);
        if (useBrand && !present) merged.Add(_brandDictionary);
        else if (!useBrand && present) merged.Remove(_brandDictionary);
    }

    private static ResourceDictionary? FindBrandDictionary(IList<ResourceDictionary> merged)
    {
        for (int i = merged.Count - 1; i >= 0; i--)
        {
            var source = merged[i].Source;
            if (source is not null && source.AbsolutePath.EndsWith("/Themes/BrandAccent.xaml", StringComparison.OrdinalIgnoreCase))
                return merged[i];
        }
        return null;
    }

    private static ElementTheme ToElementTheme(AppTheme theme) => theme switch
    {
        AppTheme.Light => ElementTheme.Light,
        AppTheme.Dark => ElementTheme.Dark,
        _ => ElementTheme.Default,
    };

    private static TitleBarTheme ToTitleBarTheme(AppTheme theme) => theme switch
    {
        AppTheme.Light => TitleBarTheme.Light,
        AppTheme.Dark => TitleBarTheme.Dark,
        _ => TitleBarTheme.UseDefaultAppMode,
    };

    private void ApplyTo(Window window)
    {
        if (window.Content is FrameworkElement root)
            root.RequestedTheme = ToElementTheme(Theme);

        // The caption buttons follow the same theme as the content.
        window.AppWindow.TitleBar.PreferredTheme = ToTitleBarTheme(Theme);
    }

    /// <summary>
    /// ThemeResources are only re-evaluated when the theme changes: a round trip
    /// forces the new SystemAccentColor* ramp to be picked up.
    /// </summary>
    private void ForceThemeResourceRefresh(Window window)
    {
        if (window.Content is not FrameworkElement root) return;
        var actual = root.ActualTheme;
        root.RequestedTheme = actual == ElementTheme.Dark ? ElementTheme.Light : ElementTheme.Dark;
        root.RequestedTheme = Theme == AppTheme.System ? actual : ToElementTheme(Theme);
    }
}
