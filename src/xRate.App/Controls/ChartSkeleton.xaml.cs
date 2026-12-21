using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace xRate.App.Controls;

/// <summary>
/// Placeholder curve shown while the first series of a chart loads (bind <see cref="IsActive"/> to
/// ChartViewModel.IsSkeletonVisible). Pulses unless Windows animations are turned off.
/// </summary>
public sealed partial class ChartSkeleton : UserControl
{
    /// <summary>Identifies the <see cref="IsActive"/> dependency property.</summary>
    public static readonly DependencyProperty IsActiveProperty = DependencyProperty.Register(
        nameof(IsActive), typeof(bool), typeof(ChartSkeleton),
        new PropertyMetadata(false, (d, _) => ((ChartSkeleton)d).Apply()));

    public ChartSkeleton()
    {
        InitializeComponent();
        Unloaded += (_, _) => PulseStoryboard.Stop();
        Loaded += (_, _) => Apply();
    }

    /// <summary>True while the placeholder is shown.</summary>
    public bool IsActive { get => (bool)GetValue(IsActiveProperty); set => SetValue(IsActiveProperty, value); }

    /// <summary>A UserControl has no peer of its own: without this one, "Loading history" is never announced.</summary>
    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);

    private void Apply()
    {
        Visibility = IsActive ? Visibility.Visible : Visibility.Collapsed;
        if (IsActive && IsLoaded && AnimationPreference.IsEnabled)
        {
            PulseStoryboard.Begin();
        }
        else
        {
            PulseStoryboard.Stop();
            SkeletonRoot.Opacity = 1;
        }
    }
}
