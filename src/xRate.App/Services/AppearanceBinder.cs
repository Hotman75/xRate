using System;
using System.ComponentModel;
using Microsoft.UI.Xaml;
using xRate.App.Appearance;
using xRate.Presentation.ViewModels;

namespace xRate.App.Services;

/// <summary>
/// Applies the theme and accent chosen in <see cref="SettingsViewModel"/> through <see cref="AppearanceService"/>,
/// at creation and on every change. Must be created on the UI thread (the ViewModel raises on it).
/// </summary>
public sealed class AppearanceBinder : IDisposable
{
    private readonly AppearanceService _appearance;
    private readonly SettingsViewModel _settings;
    private bool _disposed;

    /// <param name="appearance">Shared appearance service.</param>
    /// <param name="settings">Settings ViewModel.</param>
    /// <param name="window">Window to register with the service (its Content must be set); null if already registered.</param>
    public AppearanceBinder(AppearanceService appearance, SettingsViewModel settings, Window? window = null)
    {
        _appearance = appearance ?? throw new ArgumentNullException(nameof(appearance));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));

        _appearance.Apply(_settings.Theme, _settings.UseWindowsAccent);
        if (window is not null) _appearance.Register(window);
        _settings.PropertyChanged += OnSettingsChanged;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _settings.PropertyChanged -= OnSettingsChanged;
    }

    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(e.PropertyName)
            || e.PropertyName is nameof(SettingsViewModel.Theme) or nameof(SettingsViewModel.UseWindowsAccent))
            _appearance.Apply(_settings.Theme, _settings.UseWindowsAccent);
    }
}
