using System;
using System.Numerics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using xRate.App.Charting;
using xRate.Core.Charting;

namespace xRate.App.Controls;

/// <summary>
/// Compare chart of the chart card (phase 11 §3.4): up to four strokes of <see cref="Layout"/> (percent from the first
/// point of each series, no area), marked 0 % line, dashed grid on the value ticks, % axis (<see cref="ValueLabels"/>)
/// in a fixed left gutter, date axis (<see cref="AxisLabels"/>). Reading of <see cref="Hover"/>: vertical line, one dot
/// per series, date bubble (<see cref="HoverText"/>); the values are shown by the chips of the card. No reveal and no
/// glide. Contrast themes: the strokes get distinct dash patterns (solid, dashes, dots, dash-dot).
/// No ViewModel: the view forwards <see cref="PlotSizeChanged"/> to ComparisonViewModel.Resize, <see cref="HoverRequested"/>
/// to HoverAt, <see cref="HoverStep"/> to MoveHover and <see cref="HoverCleared"/> to ClearHover; zoom events as
/// <see cref="HistoryChart"/>. Split in partials: this file (inputs, geometry, reading, contrast strokes),
/// ComparisonChart.Input.cs (pointer, keyboard, zoom), ComparisonChart.Axis.cs (% and date axes).
/// </summary>
/// <remarks>
/// <see cref="Layout"/>, <see cref="Hover"/>, <see cref="AxisLabels"/> and <see cref="ValueLabels"/> are plain CLR
/// properties with a change hook (not dependency properties): nothing is boxed into WinRT, compiled x:Bind assigns them
/// directly (same pattern as <see cref="HistoryChart"/>).
/// </remarks>
public sealed partial class ComparisonChart : UserControl
{
    /// <summary>Identifies the <see cref="HoverText"/> dependency property.</summary>
    public static readonly DependencyProperty HoverTextProperty = DependencyProperty.Register(
        nameof(HoverText), typeof(string), typeof(ComparisonChart), new PropertyMetadata(string.Empty, OnHoverTextChanged));

    // Same placement as HistoryChart (mockup padTop 34 / padBottom 6 come with ChartPadding.HistoryChart).
    private const double HoverTop = 30, BadgeBaseline = 26, DotSize = 10;

    private readonly Path[] _paths;
    private readonly Ellipse[] _dots;
    private readonly Line[] _gridLines;
    private MultiChartLayout? _layout;
    private MultiChartHit? _hover;
    private bool _contrastWatched;

    public ComparisonChart()
    {
        InitializeComponent();
        _paths = [Series1Path, Series2Path, Series3Path, Series4Path];
        _dots = [Dot1, Dot2, Dot3, Dot4];
        _gridLines = [Grid0, Grid1, Grid2, Grid3];
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        CharacterReceived += OnCharacterReceived;
    }

    /// <summary>New size of the plot area (forward to ComparisonViewModel.Resize): Layout coordinates are relative to it.</summary>
    public event TypedEventHandler<ComparisonChart, Size>? PlotSizeChanged;

    /// <summary>Pointer reading requested at this X of the plot area (forward to ComparisonViewModel.HoverAt).</summary>
    public event TypedEventHandler<ComparisonChart, double>? HoverRequested;

    /// <summary>Keyboard step of the reading, in columns (forward to ComparisonViewModel.MoveHover).</summary>
    public event TypedEventHandler<ComparisonChart, int>? HoverStep;

    /// <summary>End of the reading: pointer left, touch lifted, Esc, focus lost (forward to ComparisonViewModel.ClearHover).</summary>
    public event TypedEventHandler<ComparisonChart, object?>? HoverCleared;

    /// <summary>Geometry to draw (ComparisonViewModel.Layout); null or empty draws nothing.</summary>
    /// <remarks>CLR property (not a dependency property), see the class remarks.</remarks>
    public MultiChartLayout? Layout
    {
        get => _layout;
        set
        {
            if (ReferenceEquals(_layout, value)) return;
            _layout = value;
            ApplyLayout();
        }
    }

    /// <summary>Column read (ComparisonViewModel.Hover); null hides the reading.</summary>
    /// <remarks>CLR property (not a dependency property), see the class remarks.</remarks>
    public MultiChartHit? Hover
    {
        get => _hover;
        set
        {
            if (Equals(_hover, value)) return;
            _hover = value;
            UpdateHoverVisuals();
        }
    }

    /// <summary>Bubble text: date read (ComparisonViewModel.HoverText); also the accessible help text.</summary>
    public string HoverText { get => (string)GetValue(HoverTextProperty); set => SetValue(HoverTextProperty, value); }

    // ---------- Lifetime ----------

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (!_contrastWatched)
        {
            _contrastWatched = true;
            HighContrastWatcher.Changed += OnHighContrastChanged;
        }
        ApplyContrastStrokes();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (!_contrastWatched) return;
        _contrastWatched = false;
        HighContrastWatcher.Changed -= OnHighContrastChanged;
    }

    // Raised off the UI thread; the callback may run after the window closed (guard of HistoryChart.SuspendGlide).
    private void OnHighContrastChanged(object? sender, EventArgs e) =>
        DispatcherQueue?.TryEnqueue(() =>
        {
            if (!IsLoaded) return;
            try
            {
                ApplyContrastStrokes();
            }
            catch (System.Runtime.InteropServices.COMException ex)
            {
                System.Diagnostics.Debug.WriteLine($"ComparisonChart: contrast strokes not applied: {ex.Message}");
            }
        });

    /// <summary>Dash patterns in contrast themes (one new collection per Path), solid strokes otherwise.</summary>
    private void ApplyContrastStrokes()
    {
        bool contrast = HighContrastWatcher.IsOn;
        for (int i = 0; i < _paths.Length; i++) ComparisonStrokeStyle.Apply(_paths[i], i, contrast);
    }

    // ---------- Geometry ----------

    private void ApplyLayout()
    {
        var layout = Layout;
        for (int i = 0; i < _paths.Length; i++)
        {
            _paths[i].Data = layout is { IsEmpty: false } && i < layout.Series.Count && !layout.Series[i].IsEmpty
                ? PathGeometryBuilder.LineOrDot(layout.Series[i].Path)
                : null;
        }
        UpdateGrid();
        UpdateHoverVisuals();
    }

    /// <summary>One dashed line per non-zero value tick, plus the marked 0 % line.</summary>
    private void UpdateGrid()
    {
        var layout = Layout;
        var ticks = layout is { IsEmpty: false } ? layout.ValueTicks : [];
        double width = Plot.ActualWidth;
        int used = 0;
        foreach (var tick in ticks)
        {
            if (used == _gridLines.Length) break;
            if (IsZero(tick.Value, layout!.ValueTickDecimals)) continue;
            var g = _gridLines[used++];
            g.X1 = 0;
            g.X2 = width;
            g.Y1 = g.Y2 = Math.Round(tick.Y) + 0.5;
            g.Visibility = Visibility.Visible;
        }
        for (int i = used; i < _gridLines.Length; i++) _gridLines[i].Visibility = Visibility.Collapsed;

        if (layout is { IsEmpty: false })
        {
            ZeroLine.X1 = 0;
            ZeroLine.X2 = width;
            ZeroLine.Y1 = ZeroLine.Y2 = Math.Round(layout.ZeroY) + 0.75;
            ZeroLine.Visibility = Visibility.Visible;
        }
        else
        {
            ZeroLine.Visibility = Visibility.Collapsed;
        }
    }

    private static bool IsZero(double value, int decimals) => Math.Round(value, Math.Clamp(decimals, 0, 15)) == 0;

    private void Plot_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        HoverLine.Y1 = HoverTop;
        HoverLine.Y2 = Math.Max(HoverTop, e.NewSize.Height);
        PlotSizeChanged?.Invoke(this, e.NewSize); // the view resizes the ViewModel: Layout and Hover follow
        UpdateGrid();
        UpdateHoverVisuals();
    }

    // ---------- Reading ----------

    private static void OnHoverTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((ComparisonChart)d).ApplyHoverText();

    private void UpdateHoverVisuals()
    {
        if (Hover is not { } hit || Layout is not { IsEmpty: false } || IsSelectingRange)
        {
            HoverLayer.Visibility = Visibility.Collapsed;
            return;
        }

        HoverLayer.Visibility = Visibility.Visible;
        HoverLine.Translation = new Vector3((float)Math.Round(hit.X), 0, 0);
        for (int i = 0; i < _dots.Length; i++)
        {
            if (i < hit.Readings.Count && hit.Readings[i] is { } reading)
            {
                var p = reading.Position;
                _dots[i].Translation = new Vector3((float)(p.X - DotSize / 2), (float)(p.Y - DotSize / 2), 0);
                _dots[i].Visibility = Visibility.Visible;
            }
            else
            {
                _dots[i].Visibility = Visibility.Collapsed;
            }
        }
        PlaceBadge(hit.X);
    }

    private void ApplyHoverText()
    {
        string text = HoverText ?? string.Empty;
        BadgeText.Text = text;
        AutomationProperties.SetHelpText(this, text);
        AnnounceReadingIfStepped(text);
        if (Hover is { } hit) PlaceBadge(hit.X);
    }

    /// <summary>Bubble centered above the column, kept inside the plot area.</summary>
    private void PlaceBadge(double x)
    {
        Badge.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double bw = Badge.DesiredSize.Width, bh = Badge.DesiredSize.Height;
        double bx = Math.Clamp(x - bw / 2, 0, Math.Max(0, Plot.ActualWidth - bw));
        Badge.Translation = new Vector3((float)Math.Round(bx), (float)(BadgeBaseline - bh), 0);
    }
}
