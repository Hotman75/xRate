using System;
using System.Collections.Generic;
using System.Numerics;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.System;
using xRate.App.Charting;
using xRate.Core.Charting;
using xRate.Presentation.Formatting;

namespace xRate.App.Controls;

/// <summary>
/// History chart (taken from prototypes/VisualProto/Controls/HistoryChart): smoothed curve and gradient area of
/// <see cref="Layout"/>, 3 dashed grid lines, date axis (<see cref="AxisLabels"/>), reading of <see cref="Hover"/>
/// (vertical line, dot, bubble <see cref="HoverText"/>) gliding over 110 ms, left-to-right reveal on new data
/// (<see cref="ChartRevealAnimation"/>). No ViewModel: the view forwards <see cref="PlotSizeChanged"/> to
/// ChartViewModel.Resize, <see cref="HoverRequested"/> to HoverAt, <see cref="HoverStep"/> to MoveHover and
/// <see cref="HoverCleared"/> to ClearHover. Keyboard: ← → move the reading, Home / End jump to the ends,
/// Esc clears it. Mouse, pen and touch (press and drag). Animations follow <see cref="AnimationPreference"/>.
/// </summary>
public sealed partial class HistoryChart : UserControl
{
    /// <summary>Identifies the <see cref="Layout"/> dependency property.</summary>
    public static readonly DependencyProperty LayoutProperty = DependencyProperty.Register(
        nameof(Layout), typeof(ChartLayout), typeof(HistoryChart), new PropertyMetadata(null, OnLayoutChanged));

    /// <summary>Identifies the <see cref="Hover"/> dependency property (boxed <see cref="ChartHit"/> or null).</summary>
    public static readonly DependencyProperty HoverProperty = DependencyProperty.Register(
        nameof(Hover), typeof(object), typeof(HistoryChart), new PropertyMetadata(null, OnHoverChanged));

    /// <summary>Identifies the <see cref="HoverText"/> dependency property.</summary>
    public static readonly DependencyProperty HoverTextProperty = DependencyProperty.Register(
        nameof(HoverText), typeof(string), typeof(HistoryChart), new PropertyMetadata(string.Empty, OnHoverTextChanged));

    /// <summary>Identifies the <see cref="AxisLabels"/> dependency property.</summary>
    public static readonly DependencyProperty AxisLabelsProperty = DependencyProperty.Register(
        nameof(AxisLabels), typeof(object), typeof(HistoryChart), new PropertyMetadata(null, OnAxisLabelsChanged));

    // Constants of the prototype (mockup: padTop 34 / padBottom 6 come with ChartPadding.HistoryChart).
    private const double HoverTop = 30, BadgeBaseline = 26, HaloSize = 18, DotSize = 11;
    private static readonly TimeSpan GlideDuration = TimeSpan.FromMilliseconds(110);

    private readonly ChartRevealAnimation _reveal;
    private readonly List<TextBlock> _axisBlocks = [];
    private bool _revealPending;
    private bool _glideEnabled;
    private bool _glideRestorePending;
    private uint? _capturedPointerId;
    private bool _pointerOver;

    public HistoryChart()
    {
        InitializeComponent();
        _reveal = new ChartRevealAnimation(CurveLayer, AreaPath, HoverLayer);
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    /// <summary>New size of the plot area (forward to ChartViewModel.Resize): Layout coordinates are relative to it.</summary>
    public event TypedEventHandler<HistoryChart, Size>? PlotSizeChanged;

    /// <summary>Pointer reading requested at this X of the plot area (forward to ChartViewModel.HoverAt).</summary>
    public event TypedEventHandler<HistoryChart, double>? HoverRequested;

    /// <summary>Keyboard step of the reading, in points (forward to ChartViewModel.MoveHover).</summary>
    public event TypedEventHandler<HistoryChart, int>? HoverStep;

    /// <summary>End of the reading: pointer left, touch lifted, Esc, focus lost (forward to ChartViewModel.ClearHover).</summary>
    public event TypedEventHandler<HistoryChart, object?>? HoverCleared;

    /// <summary>Geometry to draw (ChartViewModel.Layout); null or empty draws nothing. New data plays the reveal.</summary>
    public ChartLayout? Layout { get => (ChartLayout?)GetValue(LayoutProperty); set => SetValue(LayoutProperty, value); }

    /// <summary>Point read (ChartViewModel.Hover); null hides the reading.</summary>
    public ChartHit? Hover { get => (ChartHit?)GetValue(HoverProperty); set => SetValue(HoverProperty, value); }

    /// <summary>Bubble text "12 nov. · 1,0942" (ChartViewModel.HoverText); also the accessible help text.</summary>
    public string HoverText { get => (string)GetValue(HoverTextProperty); set => SetValue(HoverTextProperty, value); }

    /// <summary>Date axis labels with their X (ChartViewModel.AxisLabels).</summary>
    public IReadOnlyList<ChartAxisLabel>? AxisLabels
    {
        get => (IReadOnlyList<ChartAxisLabel>?)GetValue(AxisLabelsProperty);
        set => SetValue(AxisLabelsProperty, value);
    }

    // ---------- Lifetime ----------

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        SetGlide(AnimationPreference.IsEnabled);
        if (_revealPending) PlayReveal();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _reveal.Stop();
        _revealPending = false;
    }

    // ---------- Geometry ----------

    private static void OnLayoutChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((HistoryChart)d).ApplyLayout(e.OldValue as ChartLayout, e.NewValue as ChartLayout);

    private void ApplyLayout(ChartLayout? oldLayout, ChartLayout? layout)
    {
        // The hover of this layout follows right after (same index, new position): no glide for it.
        SuspendGlide();

        if (layout is null || layout.IsEmpty)
        {
            LinePath.Data = null;
            AreaPath.Data = null;
            _reveal.Stop();
            _revealPending = false;
            return;
        }

        LinePath.Data = PathGeometryBuilder.Line(layout.Path);
        AreaPath.Data = PathGeometryBuilder.Area(layout);

        if (!IsSameSeries(oldLayout, layout))
        {
            _revealPending = true;
            PlayReveal();
        }
        UpdateHoverVisuals();
    }

    /// <summary>Same data points (a resize only moved them): no reveal.</summary>
    private static bool IsSameSeries(ChartLayout? a, ChartLayout b)
    {
        if (a is null || a.Samples.Count != b.Samples.Count) return false;
        for (int i = 0; i < b.Samples.Count; i++)
        {
            var (x, y) = (a.Samples[i], b.Samples[i]);
            if (x.Date != y.Date || !x.Rate.Equals(y.Rate)) return false;
        }
        return true;
    }

    private void PlayReveal()
    {
        if (!IsLoaded || Plot.ActualWidth <= 0) return; // replayed by Loaded / SizeChanged
        _revealPending = false;
        if (AnimationPreference.IsEnabled) _reveal.Play(Plot.ActualWidth);
        else _reveal.Stop();
    }

    private void Plot_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        double w = e.NewSize.Width, h = e.NewSize.Height;
        Line[] gridLines = [Grid0, Grid1, Grid2];
        var pad = ChartPadding.HistoryChart;
        for (int i = 0; i < gridLines.Length; i++)
        {
            double y = Math.Round(pad.Top + i * Math.Max(0, h - pad.Top - pad.Bottom) / 2) + 0.5;
            gridLines[i].X1 = 0;
            gridLines[i].X2 = w;
            gridLines[i].Y1 = gridLines[i].Y2 = y;
        }
        HoverLine.Y1 = HoverTop;
        HoverLine.Y2 = Math.Max(HoverTop, h);

        _reveal.UpdateWidth(w);
        SuspendGlide();
        PlotSizeChanged?.Invoke(this, e.NewSize); // the view resizes the ViewModel: Layout and Hover follow
        if (_revealPending) PlayReveal();
        UpdateHoverVisuals();
    }

    // ---------- Reading ----------

    private static void OnHoverChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var chart = (HistoryChart)d;
        // Appearing reading: jump to its point instead of gliding from the last one.
        if (e.OldValue is null) chart.SuspendGlide();
        chart.UpdateHoverVisuals();
    }

    private static void OnHoverTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((HistoryChart)d).ApplyHoverText();

    private void UpdateHoverVisuals()
    {
        if (Hover is not { } hit || Layout is not { IsEmpty: false })
        {
            HoverLayer.Visibility = Visibility.Collapsed;
            return;
        }

        HoverLayer.Visibility = Visibility.Visible;
        var p = hit.Sample.Position;
        HoverLine.Translation = new Vector3((float)Math.Round(p.X), 0, 0);
        Halo.Translation = new Vector3((float)(p.X - HaloSize / 2), (float)(p.Y - HaloSize / 2), 0);
        Dot.Translation = new Vector3((float)(p.X - DotSize / 2), (float)(p.Y - DotSize / 2), 0);
        PlaceBadge(p.X);
    }

    private void ApplyHoverText()
    {
        string text = HoverText ?? string.Empty;
        int sep = text.IndexOf(ChartTextFormatter.HoverSeparator, StringComparison.Ordinal);
        if (sep >= 0)
        {
            BadgeDate.Text = text[..sep];
            BadgeSeparator.Text = ChartTextFormatter.HoverSeparator;
            BadgeValue.Text = text[(sep + ChartTextFormatter.HoverSeparator.Length)..];
        }
        else
        {
            BadgeDate.Text = string.Empty;
            BadgeSeparator.Text = string.Empty;
            BadgeValue.Text = text;
        }

        AutomationProperties.SetHelpText(this, text);
        if (text.Length > 0 && FocusState != FocusState.Unfocused)
        {
            FrameworkElementAutomationPeer.FromElement(this)?.RaiseNotificationEvent(
                AutomationNotificationKind.ActionCompleted,
                AutomationNotificationProcessing.MostRecent,
                text,
                "HistoryChartReading");
        }

        if (Hover is { } hit) PlaceBadge(hit.Sample.Position.X);
    }

    /// <summary>Bubble centered above the point, kept inside the plot area.</summary>
    private void PlaceBadge(double x)
    {
        Badge.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double bw = Badge.DesiredSize.Width, bh = Badge.DesiredSize.Height;
        double bx = Math.Clamp(x - bw / 2, 0, Math.Max(0, Plot.ActualWidth - bw));
        Badge.Translation = new Vector3((float)Math.Round(bx), (float)(BadgeBaseline - bh), 0);
    }

    // ---------- Glide (110 ms) ----------

    private void SetGlide(bool on)
    {
        _glideEnabled = on;
        foreach (UIElement el in new UIElement[] { HoverLine, Halo, Dot, Badge })
            el.TranslationTransition = on ? new Vector3Transition { Duration = GlideDuration } : null;
    }

    /// <summary>No glide for the moves of the current pass (resize, new layout, appearing reading).</summary>
    private void SuspendGlide()
    {
        if (_glideEnabled) SetGlide(false);
        if (_glideRestorePending) return;
        _glideRestorePending = true;
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            _glideRestorePending = false;
            SetGlide(AnimationPreference.IsEnabled);
        });
    }

    // ---------- Pointer (mouse, pen, touch) ----------

    private void Plot_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (e.Pointer.PointerDeviceType != PointerDeviceType.Mouse && Plot.CapturePointer(e.Pointer))
            _capturedPointerId = e.Pointer.PointerId;
        RequestHoverAt(e);
    }

    private void Plot_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        // Touch / pen read only while pressed (dragging); the mouse reads on hover.
        if (e.Pointer.PointerDeviceType != PointerDeviceType.Mouse && _capturedPointerId != e.Pointer.PointerId) return;
        RequestHoverAt(e);
    }

    private void Plot_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (_capturedPointerId == e.Pointer.PointerId) Plot.ReleasePointerCapture(e.Pointer);
    }

    private void Plot_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (_capturedPointerId == e.Pointer.PointerId) return; // dragging outside keeps the reading
        ClearReading();
    }

    private void Plot_PointerEnded(object sender, PointerRoutedEventArgs e)
    {
        if (_capturedPointerId != e.Pointer.PointerId) return;
        _capturedPointerId = null;
        ClearReading();
    }

    private void RequestHoverAt(PointerRoutedEventArgs e)
    {
        if (Layout is not { IsEmpty: false }) return;
        double x = Math.Clamp(e.GetCurrentPoint(Plot).Position.X, 0, Plot.ActualWidth);
        HoverRequested?.Invoke(this, x);
        e.Handled = true;
    }

    private void ClearReading()
    {
        if (Hover is not null) HoverCleared?.Invoke(this, null);
    }

    // ---------- Keyboard ----------

    protected override void OnKeyDown(KeyRoutedEventArgs e)
    {
        if (Layout is { IsEmpty: false } layout)
        {
            switch (e.Key)
            {
                case VirtualKey.Left:
                    HoverStep?.Invoke(this, -1);
                    e.Handled = true;
                    break;
                case VirtualKey.Right:
                    HoverStep?.Invoke(this, 1);
                    e.Handled = true;
                    break;
                case VirtualKey.Home:
                    HoverRequested?.Invoke(this, layout.Samples[0].Position.X);
                    e.Handled = true;
                    break;
                case VirtualKey.End:
                    HoverRequested?.Invoke(this, layout.Samples[^1].Position.X);
                    e.Handled = true;
                    break;
                case VirtualKey.Escape when Hover is not null:
                    HoverCleared?.Invoke(this, null);
                    e.Handled = true;
                    break;
            }
        }
        if (!e.Handled) base.OnKeyDown(e);
    }

    protected override void OnLostFocus(RoutedEventArgs e)
    {
        base.OnLostFocus(e);
        // A mouse still over the chart keeps its reading; keyboard / touch readings end with the focus.
        if (_capturedPointerId is null && !_pointerOver) ClearReading();
    }

    protected override void OnPointerEntered(PointerRoutedEventArgs e)
    {
        base.OnPointerEntered(e);
        _pointerOver = true;
    }

    protected override void OnPointerExited(PointerRoutedEventArgs e)
    {
        base.OnPointerExited(e);
        _pointerOver = false;
    }

    // ---------- Axis ----------

    private static void OnAxisLabelsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((HistoryChart)d).BuildAxis();

    private void BuildAxis()
    {
        var labels = AxisLabels ?? [];
        var style = (Style)Resources["AxisLabelStyle"];
        while (_axisBlocks.Count < labels.Count)
        {
            var block = new TextBlock { Style = style, HorizontalAlignment = HorizontalAlignment.Left };
            block.SizeChanged += (_, _) => PlaceAxisLabels();
            _axisBlocks.Add(block);
            Axis.Children.Add(block);
        }
        for (int i = 0; i < _axisBlocks.Count; i++)
        {
            bool used = i < labels.Count;
            _axisBlocks[i].Text = used ? labels[i].Text : string.Empty;
            _axisBlocks[i].Visibility = used ? Visibility.Visible : Visibility.Collapsed;
        }
        PlaceAxisLabels();
    }

    private void Axis_SizeChanged(object sender, SizeChangedEventArgs e) => PlaceAxisLabels();

    /// <summary>Each label centered on its X, kept inside the axis (first and last stick to the edges).</summary>
    private void PlaceAxisLabels()
    {
        var labels = AxisLabels ?? [];
        double width = Axis.ActualWidth;
        for (int i = 0; i < labels.Count && i < _axisBlocks.Count; i++)
        {
            var block = _axisBlocks[i];
            double bw = block.ActualWidth;
            double x = Math.Clamp(labels[i].X - bw / 2, 0, Math.Max(0, width - bw));
            block.Translation = new Vector3((float)Math.Round(x), 0, 0);
        }
    }
}
