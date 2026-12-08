using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using xRate.Core.Charting;

namespace xRate.App.Controls;

/// <summary>Up/down change badge of the chart card ("▲ +0.40 %"): color and arrow follow <see cref="Direction"/>.</summary>
public sealed partial class TrendPill : UserControl
{
    /// <summary>Identifies the <see cref="Direction"/> dependency property.</summary>
    public static readonly DependencyProperty DirectionProperty = DependencyProperty.Register(
        nameof(Direction), typeof(TrendDirection), typeof(TrendPill),
        new PropertyMetadata(TrendDirection.Flat, (d, _) => ((TrendPill)d).UpdateState()));

    /// <summary>Identifies the <see cref="Text"/> dependency property.</summary>
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(TrendPill), new PropertyMetadata(string.Empty));

    /// <summary>Identifies the <see cref="AlwaysShowArrow"/> dependency property.</summary>
    public static readonly DependencyProperty AlwaysShowArrowProperty = DependencyProperty.Register(
        nameof(AlwaysShowArrow), typeof(bool), typeof(TrendPill),
        new PropertyMetadata(false, (d, _) => ((TrendPill)d).UpdateState()));

    /// <summary>Neutral arrow of a flat change when <see cref="AlwaysShowArrow"/> is set.</summary>
    private const string FlatArrow = "▶";

    public TrendPill()
    {
        InitializeComponent();
        Loaded += (_, _) => UpdateState();
    }

    /// <summary>Direction of the change (Flat: neutral color, no arrow).</summary>
    public TrendDirection Direction { get => (TrendDirection)GetValue(DirectionProperty); set => SetValue(DirectionProperty, value); }

    /// <summary>Formatted change ("+0.40 %"), shown as is.</summary>
    public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }

    /// <summary>
    /// Arrow shown even for a flat change (neutral "▶", compact pills of the legend where the text has no sign);
    /// false by default: flat without arrow.
    /// </summary>
    public bool AlwaysShowArrow { get => (bool)GetValue(AlwaysShowArrowProperty); set => SetValue(AlwaysShowArrowProperty, value); }

    private void UpdateState()
    {
        // Local values of the glyph = the Flat look; the Up / Down state setters take precedence over them.
        if (AlwaysShowArrow)
        {
            GlyphText.Text = FlatArrow;
            GlyphText.Visibility = Visibility.Visible;
        }
        else
        {
            GlyphText.ClearValue(TextBlock.TextProperty);
            GlyphText.Visibility = Visibility.Collapsed;
        }

        VisualStateManager.GoToState(this, Direction switch
        {
            TrendDirection.Up => "Up",
            TrendDirection.Down => "Down",
            _ => "Flat",
        }, useTransitions: false);
    }
}
