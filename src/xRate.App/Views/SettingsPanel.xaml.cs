using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using xRate.Core.Settings;
using xRate.Presentation.ViewModels;

namespace xRate.App.Views;

/// <summary>
/// Settings: Show sparklines, Show history chart, Theme (System / Light / Dark), Accent (brand blue / Windows).
/// Changes are written by <see cref="SettingsViewModel"/>; theme and accent are applied by AppearanceBinder.
/// "Stay in tray" and the global hotkey are hidden until phase 4.
/// </summary>
public sealed partial class SettingsPanel : UserControl
{
    private SettingsViewModel? _viewModel;
    private bool _syncing;

    public SettingsPanel()
    {
        InitializeComponent();
        Loaded += (_, _) => SyncSegments();
    }

    /// <summary>ViewModel bound with compiled x:Bind.</summary>
    public SettingsViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            if (ReferenceEquals(_viewModel, value)) return;
            if (_viewModel is not null) _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel = value;
            if (_viewModel is not null) _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            Bindings?.Update();
            SyncSegments();
        }
    }

    private void OnThemeChecked(object sender, RoutedEventArgs e)
    {
        if (_syncing || _viewModel is null) return;
        _viewModel.Theme = ReferenceEquals(sender, ThemeLightButton) ? AppTheme.Light
            : ReferenceEquals(sender, ThemeDarkButton) ? AppTheme.Dark
            : AppTheme.System;
    }

    private void OnAccentChecked(object sender, RoutedEventArgs e)
    {
        if (_syncing || _viewModel is null) return;
        _viewModel.UseWindowsAccent = ReferenceEquals(sender, AccentWindowsButton);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(e.PropertyName)
            || e.PropertyName is nameof(SettingsViewModel.Theme) or nameof(SettingsViewModel.UseWindowsAccent))
            SyncSegments();
    }

    private void SyncSegments()
    {
        _syncing = true;
        try
        {
            var theme = _viewModel?.Theme ?? AppTheme.System;
            ThemeSystemButton.IsChecked = theme == AppTheme.System;
            ThemeLightButton.IsChecked = theme == AppTheme.Light;
            ThemeDarkButton.IsChecked = theme == AppTheme.Dark;

            bool windowsAccent = _viewModel?.UseWindowsAccent ?? false;
            AccentBrandButton.IsChecked = !windowsAccent;
            AccentWindowsButton.IsChecked = windowsAccent;
        }
        finally
        {
            _syncing = false;
        }
    }
}
