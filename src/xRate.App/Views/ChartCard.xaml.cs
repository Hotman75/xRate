using System;
using System.ComponentModel;
using Microsoft.UI.Xaml;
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
/// </summary>
public sealed partial class ChartCard : UserControl
{
    private ChartViewModel? _viewModel;
    private ChartViewModel? _observed;
    private bool _restPending;
    private Flyout? _customFlyout;
    private CustomRangeFlyout? _customEditor;
    private IAppTexts _texts = EnglishAppTexts.Instance;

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

    /// <summary>"History unavailable" once loading is over without data (not while the plot has no size yet).</summary>
    internal static Visibility EmptyVisibility(bool isLoading, RateSeries? series) =>
        !isLoading && (series is null || series.Points.Count < 2) ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Phase 7b: legend row shown with the plot, when it has statistics or the export button.</summary>
    internal static Visibility LegendVisibility(bool expanded, bool headerOnly, bool hasStatistics, bool exportAvailable) =>
        expanded && !headerOnly && (hasStatistics || exportAvailable) ? Visibility.Visible : Visibility.Collapsed;
}
