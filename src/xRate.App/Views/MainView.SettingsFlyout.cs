using System;
using Microsoft.UI.Xaml;
using Windows.Foundation;
using xRate.App.Windowing;

namespace xRate.App.Views;

/// <summary>
/// Height of the settings flyout: constrained to the window, it fills the room between the title bar and the Settings
/// button and scrolls inside (<see cref="MainLayout.SettingsPanelMaxHeight"/>), updated while the window is resized.
/// It never gets less room than the window showing one currency with the chart collapsed
/// (<see cref="MainLayout.SettingsMinimumClientHeight"/>): a shorter window grows before the flyout opens
/// (<see cref="HeightHost"/>, work area permitting) and gets its fitted height back when it closes.
/// </summary>
public sealed partial class MainView
{
    private XamlRoot? _settingsRoot;
    private bool _settingsHoldsHeight;

    /// <summary>Window able to grow while the settings flyout is open (the main window); null: the window keeps its size.</summary>
    public IModalHeightHost? HeightHost { get; set; }

    private void OnSettingsFlyoutOpening(object? sender, object e)
    {
        if (XamlRoot is not { } root) return;

        // Grown before the flyout is shown: a resize closes the open popups.
        double minimum = SettingsMinimumClientHeight();
        if (HeightHost is { } host && root.Size.Height + 0.5 < minimum)
        {
            host.HoldMinimumClientHeight(minimum);
            _settingsHoldsHeight = true;
            // The layout still has the old size: size the panel from the target height (Settings button in the
            // footer, at the bottom), then again from the real position after the next layout pass.
            double target = MainLayout.SettingsPanelMaxHeight(minimum - FooterRow.ActualHeight);
            if (target > 0) SettingsPanelView.MaxHeight = target;
            DispatcherQueue.TryEnqueue(UpdateSettingsPanelHeight);
        }

        if (!ReferenceEquals(_settingsRoot, root))
        {
            DetachSettingsRoot();
            _settingsRoot = root;
            _settingsRoot.Changed += OnSettingsRootChanged;
        }
        UpdateSettingsPanelHeight();
    }

    private void OnSettingsFlyoutClosed(object? sender, object e)
    {
        DetachSettingsRoot();
        if (!_settingsHoldsHeight) return;
        _settingsHoldsHeight = false;
        HeightHost?.ReleaseMinimumClientHeight();
    }

    /// <summary>Window resized (or moved to another display) while the flyout is open.</summary>
    private void OnSettingsRootChanged(XamlRoot sender, XamlRootChangedEventArgs args) =>
        // The view is laid out at the new size on the next pass: read the Settings button position then.
        DispatcherQueue.TryEnqueue(UpdateSettingsPanelHeight);

    private void DetachSettingsRoot()
    {
        if (_settingsRoot is null) return;
        _settingsRoot.Changed -= OnSettingsRootChanged;
        _settingsRoot = null;
    }

    /// <summary>The panel takes the room above the Settings button, under the title bar.</summary>
    private void UpdateSettingsPanelHeight()
    {
        if (XamlRoot is not { } root) return;
        var anchor = FooterView.SettingsAnchor;
        double anchorTop = anchor.ActualHeight > 0
            ? anchor.TransformToVisual(null).TransformPoint(new Point(0, 0)).Y
            : root.Size.Height - FooterRow.ActualHeight;
        double height = MainLayout.SettingsPanelMaxHeight(anchorTop);
        if (height > 0 && Math.Abs(SettingsPanelView.MaxHeight - height) > 0.5) SettingsPanelView.MaxHeight = height;
    }

    /// <summary>
    /// Client height of the window with one currency and the chart collapsed, title bar included: the fixed parts as
    /// laid out now (rating prompt, context bar), or their startup estimate before the first layout.
    /// </summary>
    private double SettingsMinimumClientHeight()
    {
        RefreshChartCompactHeight();
        double fixedHeight = BodyGrid.ActualHeight > 0 && ActualHeight > 0
            ? ActualHeight - AvailableBodyHeight()
            : MainLayout.EstimatedFixedHeight;
        return MainLayout.SettingsMinimumClientHeight(fixedHeight, _chartCompactHeight);
    }
}
