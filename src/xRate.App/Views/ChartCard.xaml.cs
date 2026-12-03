using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Windows.Foundation;
using xRate.App.Controls;
using xRate.Core.Charting;
using xRate.Core.History;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;

namespace xRate.App.Views;

/// <summary>
/// History chart card (3.4): pair, current rate, trend pill, range segments, collapse toggle (remembered by the
/// ViewModel) and <see cref="HistoryChart"/>. Set <see cref="ViewModel"/> after creation; the host shows the card
/// according to <see cref="ChartViewModel.IsVisible"/>.
/// Code-behind: chart events → ChartViewModel (Resize, HoverAt, MoveHover, ClearHover), range → SelectRange,
/// resting reading on the last point. The left-to-right reveal is played by <see cref="HistoryChart"/> on new data,
/// following <see cref="AnimationPreference"/>.
/// Phase 7b (T21): « Custom » segment → <see cref="CustomRangeFlyout"/> (Flyout created on first use), legend
/// Low / High / Avg and « Export CSV » (ChartViewModel.ExportCsvCommand, hidden in demo mode).
/// Phase 11 (T36-T38): four rows (header with the Compare toggle; ranges + « Reset zoom »; plot; legend or Compare chips).
/// Selection band, Ctrl+wheel, keys + / - / 0, Esc and double-click of the plots → ChartViewModel zoom (ZoomToDatesAsync,
/// StepRange, ZoomIn / ZoomOut / ResetZoom commands). <see cref="ComparisonChart"/> replaces <see cref="HistoryChart"/>
/// in Compare mode (own size: value gutter); « + » opens a menu of <see cref="ChartViewModel.CompareCandidates"/>.
/// </summary>
public sealed partial class ChartCard : UserControl
{
    private ChartViewModel? _viewModel;
    private ChartViewModel? _observed;
    private bool _restPending;
    private Flyout? _customFlyout;
    private CustomRangeFlyout? _customEditor;
    private IAppTexts _texts = EnglishAppTexts.Instance;
    private Size? _comparisonSize;

    public ChartCard()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;

        Ranges.SelectedRangeChanged += OnSelectedRangeChanged;
        Ranges.CustomRequested += OnCustomRangeRequested;
        HistoryPlot.PlotSizeChanged += OnPlotSizeChanged;
        HistoryPlot.HoverRequested += OnHoverRequested;
        HistoryPlot.HoverStep += OnHoverStep;
        HistoryPlot.HoverCleared += OnHoverCleared;
        HistoryPlot.RangeSelected += OnRangeSelected;
        HistoryPlot.ZoomRequested += OnZoomRequested;
        HistoryPlot.RangeStepRequested += OnRangeStepRequested;

        ComparisonPlot.PlotSizeChanged += OnComparisonPlotSizeChanged;
        ComparisonPlot.HoverRequested += OnComparisonHoverRequested;
        ComparisonPlot.HoverStep += OnComparisonHoverStep;
        ComparisonPlot.HoverCleared += OnComparisonHoverCleared;
        ComparisonPlot.RangeSelected += OnRangeSelected;
        ComparisonPlot.ZoomRequested += OnZoomRequested;
        ComparisonPlot.RangeStepRequested += OnRangeStepRequested;
    }

    /// <summary>Chart ViewModel, bound with compiled x:Bind.</summary>
    public ChartViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            if (ReferenceEquals(_viewModel, value)) return;
            _viewModel = value;
            if (_customEditor is not null) _customEditor.ViewModel = value;
            Bindings?.Update();
            if (IsLoaded) Attach(value);
        }
    }

    /// <summary>Interface texts (toggle name, empty state); English by default and when set to null (same as FavoritesSection).</summary>
    public IAppTexts Texts
    {
        get => _texts;
        set
        {
            var texts = value ?? EnglishAppTexts.Instance;
            if (ReferenceEquals(_texts, texts)) return;
            _texts = texts;
            Bindings?.Update();
        }
    }

    /// <summary>
    /// Header only (short window): pair, rate, trend and ranges stay, the plot and the collapse toggle are hidden.
    /// Set by the host; does not change the remembered <see cref="ChartViewModel.IsExpanded"/>.
    /// </summary>
    public bool IsHeaderOnly
    {
        get => (bool)GetValue(IsHeaderOnlyProperty);
        set => SetValue(IsHeaderOnlyProperty, value);
    }

    public static readonly DependencyProperty IsHeaderOnlyProperty = DependencyProperty.Register(
        nameof(IsHeaderOnly), typeof(bool), typeof(ChartCard), new PropertyMetadata(false));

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
        ApplyComparisonSize();
        _ = viewModel.LoadAsync(); // no-op when hidden, collapsed or already loaded; never throws
        ScheduleRestingReading();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // New series (Hover reset to null right after Layout) or reading cleared: back to the last point.
        if (e.PropertyName is nameof(ChartViewModel.Hover) or nameof(ChartViewModel.Layout)) ScheduleRestingReading();
        // Phase 11: back to the single chart (series served by the cache, Layout may not change) or to the Compare
        // chart (its plot keeps the size measured last time it was shown: no SizeChanged).
        if (e.PropertyName is nameof(ChartViewModel.IsCompare))
        {
            ScheduleRestingReading();
            ApplyComparisonSize();
        }
    }

    /// <summary>
    /// Resting reading on the last point (mockup: the bubble is always shown). Deferred: the ViewModel resets
    /// Hover after publishing a new Layout, within the same call. Skipped once the card left the tree: hiding the
    /// window at exit clears the reading (pointer exited), and the callback may run after the window closed, its
    /// ViewModel disposed and XAML stopped (the chart would then start work that fails on a dead UI thread).
    /// </summary>
    private void ScheduleRestingReading()
    {
        if (_restPending) return;
        _restPending = true;
        DispatcherQueue.TryEnqueue(() =>
        {
            _restPending = false;
            if (!IsLoaded) return;
            // Phase 11: single chart only (the Compare chips show the change over the window when nothing is read).
            if (_observed is { IsCompare: false, Hover: null, Layout: { IsEmpty: false } layout } vm)
            {
                vm.HoverIndex(layout.Samples.Count - 1);
                HistoryPlot.IsReadingAtRest = true; // Esc skips a resting reading (straight to the zoom reset)
            }
        });
    }

    // ---------- Chart ----------

    private void OnPlotSizeChanged(HistoryChart sender, Size size)
    {
        _viewModel?.Resize(size.Width, size.Height);
        // ChartViewModel.Resize also sizes the Compare chart, whose plot is narrower (value gutter): keep its own size.
        ApplyComparisonSize();
    }

    private void OnHoverRequested(HistoryChart sender, double x)
    {
        HistoryPlot.IsReadingAtRest = false;
        _viewModel?.HoverAt(x);
    }

    private void OnHoverStep(HistoryChart sender, int delta)
    {
        HistoryPlot.IsReadingAtRest = false;
        _viewModel?.MoveHover(delta);
    }

    private void OnHoverCleared(HistoryChart sender, object? args)
    {
        HistoryPlot.IsReadingAtRest = false;
        _viewModel?.ClearHover();
    }

    // ---------- Compare chart (phase 11) ----------

    private void OnComparisonPlotSizeChanged(ComparisonChart sender, Size size)
    {
        _comparisonSize = size;
        ApplyComparisonSize();
    }

    /// <summary>Size of the Compare plot, once measured (it stays collapsed outside Compare mode).</summary>
    private void ApplyComparisonSize()
    {
        if (_comparisonSize is { } size && _viewModel is { IsCompare: true } vm)
        {
            vm.Comparison.Resize(size.Width, size.Height);
        }
    }

    private void OnComparisonHoverRequested(ComparisonChart sender, double x) => _viewModel?.Comparison.HoverAt(x);

    private void OnComparisonHoverStep(ComparisonChart sender, int delta) => _viewModel?.Comparison.MoveHover(delta);

    private void OnComparisonHoverCleared(ComparisonChart sender, object? args) => _viewModel?.Comparison.ClearHover();

    /// <summary>« + » chip: menu of the favorites not compared yet (closures: no Command / Tag passed to XAML).</summary>
    private void AddToComparisonButton_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel is not { } vm || vm.CompareCandidates.Count == 0) return;
        var menu = new MenuFlyout { Placement = FlyoutPlacementMode.BottomEdgeAlignedLeft };
        foreach (string code in vm.CompareCandidates)
        {
            var item = new MenuFlyoutItem { Text = code };
            AutomationProperties.SetAutomationId(item, $"ChartCompareCandidate_{code}");
            item.Click += (_, _) =>
            {
                if (vm.ToggleComparedCommand.CanExecute(code)) vm.ToggleComparedCommand.Execute(code);
            };
            menu.Items.Add(item);
        }
        menu.ShowAt(AddToComparisonButton);
    }

    // ---------- Zoom (phase 11) ----------

    /// <summary>Selection band released: zoom on its dates (any order; widened to 7 days by the ViewModel).</summary>
    private void OnRangeSelected(object sender, PlotDateRange range) => _ = _viewModel?.ZoomToDatesAsync(range.From, range.To);

    /// <summary>Ctrl+wheel: next shorter (&lt; 0) or longer (&gt; 0) preset range.</summary>
    private void OnRangeStepRequested(object sender, int direction) => _ = _viewModel?.StepRange(direction);

    /// <summary>+ / - / 0, Esc (last level) and double-click: handled only when the command can run.</summary>
    private void OnZoomRequested(object sender, PlotZoomRequestedEventArgs args)
    {
        ICommand? command = args.Command switch
        {
            PlotZoomCommand.ZoomIn => _viewModel?.ZoomInCommand,
            PlotZoomCommand.ZoomOut => _viewModel?.ZoomOutCommand,
            PlotZoomCommand.Reset => _viewModel?.ResetZoomCommand,
            _ => null,
        };
        if (command is null || !command.CanExecute(null)) return;
        command.Execute(null);
        args.Handled = true;
    }

    // ---------- Range ----------

    private void OnSelectedRangeChanged(object? sender, HistoryRange range)
    {
        // The one-way x:Bind of SelectedRange echoes the ViewModel value back: ignore it.
        // Phase 7b: the same preset while a free range is shown is a real change (leaves the free range).
        if (_viewModel is null || (_viewModel.Range == range && !_viewModel.IsCustomRange)) return;
        if (_viewModel.SelectRangeCommand is { } command && command.CanExecute(range)) command.Execute(range);
    }

    // ---------- Custom range (phase 7b) ----------

    /// <summary>« Custom » segment activated: opens the free range editor under it.</summary>
    private void OnCustomRangeRequested(object? sender, EventArgs e)
    {
        if (_viewModel is not { IsCustomRangeAvailable: true }) return;
        if (_customFlyout is null)
        {
            _customEditor = new CustomRangeFlyout { ViewModel = _viewModel };
            _customEditor.Applied += OnCustomRangeApplied;
            _customFlyout = new Flyout { Content = _customEditor, Placement = FlyoutPlacementMode.Bottom };
            _customFlyout.Opened += (_, _) => _customEditor.FocusFirst();
            _customFlyout.Closed += (_, _) => Ranges.SyncSelection(); // not applied: back to the segment shown
        }
        _customEditor!.ViewModel = _viewModel;
        _customEditor.PrepareDates();
        _customFlyout.ShowAt(Ranges.CustomAnchor);
    }

    private void OnCustomRangeApplied(object? sender, EventArgs e) => _customFlyout?.Hide();

    // ---------- x:Bind functions ----------

    internal static TrendDirection DirectionOf(Trend? trend) => trend?.Direction ?? TrendDirection.Flat;

    internal static Visibility VisibleIfText(string? text) =>
        string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;

    internal static bool? Checked(bool value) => value;

    /// <summary>"Hide chart" when expanded, "Show chart" when collapsed (toggle name and tooltip).</summary>
    internal static string ToggleText(IAppTexts? texts, bool expanded) =>
        texts is null ? string.Empty : expanded ? texts.HideChart : texts.ShowChart;

    internal static Visibility CollapsedIf(bool value) => value ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>Plot shown when expanded, unless the card is reduced to its header.</summary>
    internal static Visibility PlotVisibility(bool expanded, bool headerOnly) =>
        expanded && !headerOnly ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Chevron up when expanded (collapse), down when collapsed (expand).</summary>
    internal static string ExpandGlyph(bool expanded) => expanded ? "" : "";

    /// <summary>Ring only while loading with nothing to show (a reload keeps the previous curve).</summary>
    internal static bool ShowLoading(bool isLoading, bool hasData) => isLoading && !hasData;

    /// <summary>
    /// Phase 11: ring of the chart shown, after 150 ms of loading (IsLoadingIndicatorVisible) and with nothing to show
    /// (a reload keeps the previous curves).
    /// </summary>
    internal static bool RingActive(bool compare, bool indicator, bool hasData, bool compareIndicator, bool compareHasData) =>
        compare ? compareIndicator && !compareHasData : indicator && !hasData;

    /// <summary>"History unavailable" once loading is over without data (not while the plot has no size yet).</summary>
    internal static Visibility EmptyVisibility(bool isLoading, RateSeries? series) =>
        !isLoading && (series is null || series.Points.Count < 2) ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>
    /// Phase 11: "History unavailable" of the chart shown (Compare: no series with valid points could be loaded,
    /// <see cref="ComparisonViewModel.HasSeries"/>, independent of the plot size).
    /// </summary>
    internal static Visibility EmptyVisibilityFor(bool compare, bool isLoading, RateSeries? series, bool compareLoading, bool compareHasSeries) =>
        !compare ? EmptyVisibility(isLoading, series)
        : !compareLoading && !compareHasSeries ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Phase 11: Compare chips under the plot, in place of the legend.</summary>
    internal static Visibility ChipsVisibility(bool expanded, bool headerOnly, bool compare) =>
        expanded && !headerOnly && compare ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Phase 11: « + » enabled while fewer than four series are shown and a favorite remains.</summary>
    internal static bool CanAdd(bool canAdd, IReadOnlyList<string>? candidates) => canAdd && candidates is { Count: > 0 };

    /// <summary>Phase 11: disabled « + » chip at 0.38 (mockup .chip.add.dis).</summary>
    internal static double AddChipOpacity(bool canAdd, IReadOnlyList<string>? candidates) => CanAdd(canAdd, candidates) ? 1 : 0.38;

    /// <summary>Phase 11: « Add to comparison », or « Up to 4 currencies » once the limit is reached.</summary>
    internal static string AddTooltip(bool canAdd, string? addText, string? limitText) =>
        (canAdd ? addText : limitText) ?? string.Empty;

    /// <summary>Phase 7b: legend row shown with the plot, when it has statistics or the export button.</summary>
    internal static Visibility LegendVisibility(bool expanded, bool headerOnly, bool hasStatistics, bool exportAvailable) =>
        expanded && !headerOnly && (hasStatistics || exportAvailable) ? Visibility.Visible : Visibility.Collapsed;
}
