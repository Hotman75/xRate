using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using xRate.App.Helpers;
using xRate.Presentation.Sync;

namespace xRate.App.Views;

/// <summary>
/// Footer: Settings button, status dot + text, Offline / Update failed badge, progress ring, Refresh button.
/// Set <see cref="ViewModel"/> after creation. Settings: handle <see cref="SettingsRequested"/> or attach a flyout
/// with <see cref="SettingsFlyout"/> (anchored to <see cref="SettingsAnchor"/>).
/// </summary>
public sealed partial class SyncFooter : UserControl
{
    private SyncStatusViewModel? _viewModel;

    public SyncFooter()
    {
        InitializeComponent();
        // Footer buttons regain focus on window activation: no tooltip unless hovered.
        PointerOnlyToolTip.Attach(SettingsButton);
        PointerOnlyToolTip.Attach(HistoryButton);
        PointerOnlyToolTip.Attach(RefreshButton);
    }

    /// <summary>Raised when the Settings button is clicked.</summary>
    public event EventHandler? SettingsRequested;

    /// <summary>ViewModel bound with compiled x:Bind.</summary>
    public SyncStatusViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            if (ReferenceEquals(_viewModel, value)) return;
            _viewModel = value;
            Bindings?.Update();
        }
    }

    /// <summary>Settings button (anchor for a flyout shown by the host).</summary>
    public FrameworkElement SettingsAnchor => SettingsButton;

    /// <summary>Flyout opened by the Settings button (usable instead of <see cref="SettingsRequested"/>).</summary>
    public FlyoutBase? SettingsFlyout
    {
        get => SettingsButton.Flyout;
        set => SettingsButton.Flyout = value;
    }

    private void OnSettingsClick(object sender, RoutedEventArgs e) => SettingsRequested?.Invoke(this, EventArgs.Empty);

    internal static Visibility ToVisibility(bool value) =>
        value ? Visibility.Visible : Visibility.Collapsed;

    internal static Visibility ToVisibilityInverse(bool value) =>
        value ? Visibility.Collapsed : Visibility.Visible;

    internal static double IconOpacity(bool isSyncing) => isSyncing ? 0 : 1;
}
