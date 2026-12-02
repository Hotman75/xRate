using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace xRate.App.Views;

/// <summary>
/// Phase 7b: "History" button next to Settings, opening the conversion history flyout given by the host
/// (<see cref="HistoryFlyout"/>); hidden while no flyout is attached.
/// </summary>
public sealed partial class SyncFooter
{
    /// <summary>Flyout opened by the History button (a <see cref="HistoryPanel"/>); null hides the button.</summary>
    public FlyoutBase? HistoryFlyout
    {
        get => HistoryButton.Flyout;
        set
        {
            HistoryButton.Flyout = value;
            HistoryButton.Visibility = value is null ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>History button (anchor of the history flyout).</summary>
    public FrameworkElement HistoryAnchor => HistoryButton;
}
