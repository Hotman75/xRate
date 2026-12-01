using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using xRate.App.Controls;
using xRate.Core.Charting;
using xRate.Core.History;
using xRate.Presentation.ViewModels;

namespace xRate.App.Views;

/// <summary>
/// History chart card (3.4): pair, current rate, trend pill, range segments, collapse toggle (remembered by the
/// ViewModel) and <see cref="HistoryChart"/>. Set <see cref="ViewModel"/> after creation; the host shows the card
/// according to <see cref="ChartViewModel.IsVisible"/>.
/// Code-behind: chart events → ChartViewModel (Resize, HoverAt, MoveHover, ClearHover), range → SelectRange,
/// resting reading on the last point. The left-to-right reveal is played by <see cref="HistoryChart"/> on new data,
/// following <see cref="AnimationPreference"/>.
/// </summary>
public sealed partial class ChartCard : UserControl
{
    private ChartViewModel? _viewModel;
    private ChartViewModel? _observed;
    private bool _restPending;

    public ChartCard()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;

        Ranges.Loaded += OnRangesLoaded;
        Ranges.SelectedRangeChanged += OnSelectedRangeChanged;
        HistoryPlot.PlotSizeChanged += OnPlotSizeChanged;
        HistoryPlot.HoverRequested += OnHoverRequested;
        HistoryPlot.HoverStep += OnHoverStep;
        HistoryPlot.HoverCleared += OnHoverCleared;
    }

    /// <summary>Chart ViewModel, bound with compiled x:Bind.</summary>
    public ChartViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            if (ReferenceEquals(_viewModel, value)) return;
            _viewModel = value;
            Bindings?.Update();
            if (IsLoaded) Attach(value);
        }
    }

    // ---------- Lifetime ----------

    private void OnLoaded(object sender, RoutedEventArgs e) => Attach(_viewModel);

    private void OnUnloaded(object sender, RoutedEventArgs e) => Attach(null);

    /// <summary>Follows <paramref name="viewModel"/> (resting reading) and asks for its series; null stops.</summary>
    private void Attach(ChartViewModel? viewModel)
    {
        if (ReferenceEquals(_observed, viewModel)) return;
        if (_observed is not null) _observed.PropertyChanged -= OnViewModelPropertyChanged;
        _observed = viewModel;
        if (viewModel is null) return;
        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        _ = viewModel.LoadAsync(); // no-op when hidden, collapsed or already loaded; never throws
        ScheduleRestingReading();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // New series (Hover reset to null right after Layout) or reading cleared: back to the last point.
        if (e.PropertyName is nameof(ChartViewModel.Hover) or nameof(ChartViewModel.Layout)) ScheduleRestingReading();
    }

    /// <summary>
    /// Resting reading on the last point (mockup: the bubble is always shown). Deferred: the ViewModel resets
    /// Hover after publishing a new Layout, within the same call.
    /// </summary>
    private void ScheduleRestingReading()
    {
        if (_restPending) return;
        _restPending = true;
        DispatcherQueue.TryEnqueue(() =>
        {
            _restPending = false;
            if (_observed is { Hover: null, Layout: { IsEmpty: false } layout } vm) vm.HoverIndex(layout.Samples.Count - 1);
        });
    }

    // ---------- Chart ----------

    private void OnPlotSizeChanged(HistoryChart sender, Size size) => _viewModel?.Resize(size.Width, size.Height);

    private void OnHoverRequested(HistoryChart sender, double x) => _viewModel?.HoverAt(x);

    private void OnHoverStep(HistoryChart sender, int delta) => _viewModel?.MoveHover(delta);

    private void OnHoverCleared(HistoryChart sender, object? args) => _viewModel?.ClearHover();

    // ---------- Range ----------

    private void OnSelectedRangeChanged(object? sender, HistoryRange range)
    {
        // The one-way x:Bind of SelectedRange echoes the ViewModel value back: ignore it.
        if (_viewModel is null || _viewModel.Range == range) return;
        if (_viewModel.SelectRangeCommand is { } command && command.CanExecute(range)) command.Execute(range);
    }

    /// <summary>
    /// AutomationIds of the plan (RangeButton_1W…5Y) on the segments of <see cref="RangeSelector"/>, whose own ids
    /// are RangeSelector_Week…: mapped here without touching the control (shared file).
    /// </summary>
    private void OnRangesLoaded(object sender, RoutedEventArgs e) => MapRangeAutomationIds(Ranges);

    private static void MapRangeAutomationIds(DependencyObject parent)
    {
        int count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is RadioButton segment)
            {
                string? id = AutomationProperties.GetAutomationId(segment) switch
                {
                    "RangeSelector_Week" => "RangeButton_1W",
                    "RangeSelector_Month" => "RangeButton_1M",
                    "RangeSelector_Year" => "RangeButton_1Y",
                    "RangeSelector_FiveYears" => "RangeButton_5Y",
                    _ => null,
                };
                if (id is not null) AutomationProperties.SetAutomationId(segment, id);
                continue;
            }
            MapRangeAutomationIds(child);
        }
    }

    // ---------- x:Bind functions ----------

    internal static TrendDirection DirectionOf(Trend? trend) => trend?.Direction ?? TrendDirection.Flat;

    internal static Visibility VisibleIfText(string? text) =>
        string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;

    internal static bool? Checked(bool value) => value;

    /// <summary>Chevron up when expanded (collapse), down when collapsed (expand).</summary>
    internal static string ExpandGlyph(bool expanded) => expanded ? "" : "";

    /// <summary>Ring only while loading with nothing to show (a reload keeps the previous curve).</summary>
    internal static bool ShowLoading(bool isLoading, bool hasData) => isLoading && !hasData;

    /// <summary>"History unavailable" once loading is over without data (not while the plot has no size yet).</summary>
    internal static Visibility EmptyVisibility(bool isLoading, RateSeries? series) =>
        !isLoading && (series is null || series.Points.Count < 2) ? Visibility.Visible : Visibility.Collapsed;
}
