using System;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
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
/// Split in partials: this file (inputs, geometry, reading, glide), HistoryChart.Input.cs (pointer, keyboard,
/// focus), HistoryChart.Selection.cs (phase 11 zoom: band, double-click, Ctrl+wheel, « + » « - » « 0 »),
/// HistoryChart.Axis.cs (date axis).
/// </summary>
/// <remarks>
/// <see cref="Layout"/>, <see cref="Hover"/> and <see cref="AxisLabels"/> carry .NET objects that are not WinRT
/// types: they are plain CLR properties with a change hook, not dependency properties, so nothing is boxed into
/// WinRT (no runtime-generated adapters, safe with PublishTrimmed / AOT). Compiled x:Bind accepts them as targets,
/// OneWay included: the generated XamlBindingSetters assign the property directly (<c>obj.Layout = value</c>),
/// the source's INotifyPropertyChanged drives the updates. Not usable with {Binding}, styles or animations.
/// <see cref="HoverText"/> (string) stays a dependency property.
/// </remarks>
public sealed partial class HistoryChart : UserControl
{
    /// <summary>Identifies the <see cref="HoverText"/> dependency property.</summary>
    public static readonly DependencyProperty HoverTextProperty = DependencyProperty.Register(
        nameof(HoverText), typeof(string), typeof(HistoryChart), new PropertyMetadata(string.Empty, OnHoverTextChanged));

    // Constants of the prototype (mockup: padTop 34 / padBottom 6 come with ChartPadding.HistoryChart).
    private const double HoverTop = 30, BadgeBaseline = 26, HaloSize = 18, DotSize = 11;
    private static readonly TimeSpan GlideDuration = TimeSpan.FromMilliseconds(110);

    private readonly ChartRevealAnimation _reveal;
    private ChartLayout? _layout;
    private ChartHit? _hover;
    private bool _revealPending;
    private bool _glideEnabled;
    private bool _glideRestorePending;

    public HistoryChart()
    {
        InitializeComponent();
        _reveal = new ChartRevealAnimation(CurveLayer, AreaPath, HoverLayer);
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        CharacterReceived += OnCharacterReceived;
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
    /// <remarks>CLR property (not a dependency property), see the class remarks.</remarks>
    public ChartLayout? Layout
    {
        get => _layout;
        set
        {
            if (ReferenceEquals(_layout, value)) return;
            var old = _layout;
            _layout = value;
            ApplyLayout(old, value);
        }
    }

    /// <summary>Point read (ChartViewModel.Hover); null hides the reading.</summary>
    /// <remarks>CLR property (not a dependency property), see the class remarks.</remarks>
    public ChartHit? Hover
    {
        get => _hover;
        set
        {
            if (Nullable.Equals(_hover, value)) return;
            bool appearing = _hover is null;
            _hover = value;
            // Appearing reading: jump to its point instead of gliding from the last one.
            if (appearing) SuspendGlide();
            UpdateHoverVisuals();
        }
    }

    /// <summary>Bubble text "12 nov. · 1,0942" (ChartViewModel.HoverText); also the accessible help text.</summary>
    public string HoverText { get => (string)GetValue(HoverTextProperty); set => SetValue(HoverTextProperty, value); }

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

    private static void OnHoverTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((HistoryChart)d).ApplyHoverText();

    private void UpdateHoverVisuals()
    {
        if (Hover is not { } hit || Layout is not { IsEmpty: false } || IsSelectingRange)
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
        // Announce keyboard steps only: mouse hover would flood the screen reader.
        if (_announceReading && text.Length > 0 && FocusState != FocusState.Unfocused)
        {
            _announceReading = false;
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
            // Out of the tree (window closed, app exiting): OnLoaded restores the glide if it comes back. After
            // Application.Exit the queue still drains, and creating a Vector3Transition then throws RPC_E_WRONG_THREAD;
            // an exception leaving a DispatcherQueue callback is a fail-fast (0xc000027b in CoreMessagingXP.dll).
            if (!IsLoaded) return;
            try
            {
                SetGlide(AnimationPreference.IsEnabled);
            }
            catch (COMException ex)
            {
                Debug.WriteLine($"HistoryChart: glide not restored: {ex.Message}");
            }
        });
    }
}
