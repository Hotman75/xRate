using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Shapes;
using xRate.App.Charting;
using xRate.Core.Charting;
using xRate.Core.History;

namespace xRate.App.Controls;

/// <summary>
/// Mini-curve of a favorite row (taken from prototypes/VisualProto/Controls/Sparkline.xaml): series projected by
/// <see cref="ChartGeometry"/> (no value margin, like the prototype), drawn in UpBrush / DownBrush / FlatBrush
/// according to <see cref="Trend"/>. A null, empty or invalid series draws nothing (no exception).
/// </summary>
public sealed partial class Sparkline : UserControl
{
    /// <summary>Identifies the <see cref="Trend"/> dependency property.</summary>
    public static readonly DependencyProperty TrendProperty = DependencyProperty.Register(
        nameof(Trend), typeof(TrendDirection), typeof(Sparkline), new PropertyMetadata(TrendDirection.Flat, OnChanged));

    /// <summary>Margins of the curve inside the control (room for the 1.5 px round caps), as in the prototype.</summary>
    private static readonly ChartPadding s_padding = new(1, 2, 1, 2);

    private RateSeries? _series;

    public Sparkline()
    {
        InitializeComponent();
        SizeChanged += (_, _) => Redraw();
    }

    /// <summary>Rate series to draw (FavoriteRowViewModel.Sparkline); null draws nothing.</summary>
    /// <remarks>
    /// Plain CLR property, not a dependency property: RateSeries is a .NET object, not a WinRT type, and would be
    /// boxed through a runtime-generated adapter (fragile with PublishTrimmed / AOT). Compiled x:Bind accepts it as a
    /// target, OneWay included (the generated setter assigns <c>obj.Series = value</c>); not usable with {Binding}.
    /// </remarks>
    public RateSeries? Series
    {
        get => _series;
        set
        {
            if (ReferenceEquals(_series, value)) return;
            _series = value;
            Redraw();
        }
    }

    /// <summary>Direction of the change (FavoriteRowViewModel.Trend): selects the stroke color.</summary>
    public TrendDirection Trend { get => (TrendDirection)GetValue(TrendProperty); set => SetValue(TrendProperty, value); }

    /// <summary>
    /// Generic peer so UI tests can find the curve (AutomationId <c>Sparkline</c>). The control stays in the Raw view
    /// (AccessibilityView="Raw" in XAML): screen readers, which use the Control view, still skip it.
    /// </summary>
    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((Sparkline)d).Redraw();

    private void Redraw()
    {
        UpPath.Data = null;
        DownPath.Data = null;
        FlatPath.Data = null;

        if (Series?.Points is not { Count: > 0 } points) return;
        double width = ActualWidth > 0 ? ActualWidth : Width;
        double height = ActualHeight > 0 ? ActualHeight : Height;
        var layout = ChartGeometry.Build(points, width, height, s_padding, valueMargin: 0);
        if (layout.IsEmpty) return;

        Path target = Trend switch
        {
            TrendDirection.Up => UpPath,
            TrendDirection.Down => DownPath,
            _ => FlatPath,
        };
        target.Data = PathGeometryBuilder.Line(layout.Path);
    }
}
