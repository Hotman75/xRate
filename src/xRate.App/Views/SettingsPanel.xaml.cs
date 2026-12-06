using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using xRate.Core.Settings;
using xRate.Presentation.ViewModels;

namespace xRate.App.Views;

/// <summary>
/// Settings: Show sparklines, Show history chart, Theme (System / Light / Dark), Accent (brand blue / Windows).
/// Changes are written by <see cref="SettingsViewModel"/>; theme and accent are applied by AppearanceBinder.
/// Global shortcut (toggle, <see cref="HotkeyRecorder"/> → <see cref="SettingsViewModel.TrySetHotkey"/>,
/// Reset, status) and "Keep xRate in the notification area" (<see cref="SettingsViewModel.StayInTray"/>).
/// "Rate alerts" (<see cref="AlertsSection"/>, <see cref="Alerts"/>); the panel scrolls vertically.
/// "Convert clipboard shortcut" (<see cref="ClipboardShortcutSection"/>, same ViewModel), "Quick convert shortcut"
/// (<see cref="QuickConvertShortcutSection"/>, same ViewModel), "Keep conversion
/// history", "Fees" and "Backup" (<see cref="Fees"/>, <see cref="Backup"/>, see SettingsPanel.ConversionTools.cs).
/// "Language" (<see cref="LanguageSection"/>, <see cref="LanguageSettings"/>) after the appearance settings.
/// "Start with Windows" after "Keep in tray" (system state re-read each time the panel opens).
/// </summary>
public sealed partial class SettingsPanel : UserControl
{
    private SettingsViewModel? _viewModel;
    private SettingsViewModel? _observed; // PropertyChanged followed while loaded
    private bool _syncing;

    public SettingsPanel()
    {
        InitializeComponent();
        Loaded += (_, _) => Observe(_viewModel); // before SyncSegments: catches up with changes made while unloaded
        Unloaded += (_, _) => { if (!IsLoaded) Observe(null); }; // late Unloaded after a new Loaded: keep following
        Loaded += (_, _) => SyncSegments();
        Loaded += OnLoadedRefreshAlerts;
        Loaded += OnLoadedRefreshStartup;
        HotkeyRecorderControl.RecordingChanged += OnHotkeyRecordingChanged;
    }

    /// <summary>
    /// Rate alerts of the "Rate alerts" section; null hides the section. Reloaded each time the panel
    /// opens (another process, the background task, may have changed alerts.json).
    /// </summary>
    public AlertsViewModel? Alerts
    {
        get => AlertsSectionView.ViewModel;
        set
        {
            AlertsSectionView.ViewModel = value;
            AlertsSectionView.Visibility = value is null ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>Interface language of the "Language" section; null hides the section. Disposed by the owner.</summary>
    public LanguageViewModel? LanguageSettings
    {
        get => LanguageSectionView.ViewModel;
        set
        {
            LanguageSectionView.ViewModel = value;
            LanguageSectionView.Visibility = value is null ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>"Start with Windows" state re-read (the user may have changed it in Windows settings).</summary>
    private void OnLoadedRefreshStartup(object sender, RoutedEventArgs e) => _ = _viewModel?.RefreshStartupAsync();

    private void OnLoadedRefreshAlerts(object sender, RoutedEventArgs e)
    {
        if (AlertsSectionView.ViewModel is not { } alerts) return;
        alerts.RefreshStatus(); // notifications may have been turned on or off in Windows
        _ = alerts.LoadAsync();
    }

    /// <summary>ViewModel bound with compiled x:Bind.</summary>
    public SettingsViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            if (ReferenceEquals(_viewModel, value)) return;
            HotkeyRecorderControl.CancelRecording(); // resumes the shortcut of the previous ViewModel
            _viewModel = value;
            Observe(IsLoaded ? value : null); // followed while the panel is loaded only
            ClipboardShortcutView.ViewModel = value;
            QuickConvertShortcutView.ViewModel = value;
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

    /// <summary>Shortcut captured by the recorder: accepted when the ViewModel takes it (valid, not refused by Windows).</summary>
    private void OnHotkeyRecorded(HotkeyRecorder sender, HotkeyRecordedEventArgs args)
    {
        if (_viewModel is null) return;
        args.Accepted = _viewModel.TrySetHotkey(args.Modifiers, args.Key);
    }

    /// <summary>Global shortcut suspended while the recorder listens (the current one must reach it), then restored.</summary>
    private void OnHotkeyRecordingChanged(HotkeyRecorder sender, bool recording) => _viewModel?.SetHotkeyRecording(recording);

    private void OnHotkeyResetClick(object sender, RoutedEventArgs e)
    {
        HotkeyRecorderControl.CancelRecording();
        if (_viewModel?.ResetHotkeyCommand.CanExecute(null) == true) _viewModel.ResetHotkeyCommand.Execute(null);
    }

    // ---------- x:Bind functions ----------

    /// <summary>Reset: only when the shortcut is on and not already Ctrl+Alt+X.</summary>
    internal static bool ResetEnabled(bool hotkeyEnabled, bool isDefaultHotkey) => hotkeyEnabled && !isDefaultHotkey;

    internal static Visibility CollapsedIf(bool value) => value ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>Follows the PropertyChanged of <paramref name="viewModel"/> only (null: none); Loaded / Unloaded.</summary>
    private void Observe(SettingsViewModel? viewModel)
    {
        if (ReferenceEquals(_observed, viewModel)) return;
        if (_observed is not null) _observed.PropertyChanged -= OnViewModelPropertyChanged;
        _observed = viewModel;
        if (viewModel is not null) viewModel.PropertyChanged += OnViewModelPropertyChanged;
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
