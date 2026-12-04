using System;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using xRate.Presentation.Windowing;

namespace xRate.App.Views;

/// <summary>
/// RETOURS-TESTS §7 R1-R2: natural heights of the main screen for the window fitted to its content. The view raises
/// <see cref="ContentHeightChanged"/> when its natural height may have changed (rows added or removed, limit notice,
/// chart expanded / collapsed / hidden, Compare on / off, first layout); the window host (ContentHeightFitter) then reads
/// <see cref="MeasureContent"/> and resizes the window. Window size changes never raise it (no resize loop, manual
/// resizing stays free).
/// </summary>
public sealed partial class MainView
{
    /// <summary>The natural content height may have changed: the host may fit the window height again.</summary>
    public event EventHandler? ContentHeightChanged;

    private void InitializeContentFit()
    {
        Loaded += OnContentFitLoaded;
        FavoritesView.NoticeHeightChanged += OnNoticeHeightChanged;
    }

    /// <summary>
    /// Natural heights of the view in logical pixels, title bar excluded (the host adds it to
    /// <see cref="ContentFitInput.FixedHeight"/> and <see cref="ContentFitInput.ExpandedMinimumClientHeight"/>); null before the first
    /// layout. Call after a layout pass (the host calls UpdateLayout first): a collapsed chart gives its measured height.
    /// </summary>
    public ContentFitInput? MeasureContent()
    {
        if (_viewModel is null || BodyGrid.ActualHeight <= 0 || ActualHeight <= 0) return null;

        RefreshChartCompactHeight();
        return BuildFitInput(
            ActualHeight - AvailableBodyHeight(),
            MainLayout.NaturalFavoritesHeight(_viewModel.Favorites.RowCount, FavoritesView.NoticeHeight));
    }

    /// <summary>
    /// Startup estimate before the first layout (window still hidden), title bar excluded: fixed parts from
    /// <see cref="MainLayout.EstimatedFixedHeight"/> (rating prompt, context bar and notice closed), rows and chart state
    /// from the ViewModels. Null before <c>Initialize</c>.
    /// </summary>
    public ContentFitInput? EstimateContent() =>
        _viewModel is null
            ? null
            : BuildFitInput(MainLayout.EstimatedFixedHeight, MainLayout.NaturalFavoritesHeight(_viewModel.Favorites.RowCount));

    private ContentFitInput BuildFitInput(double fixedHeight, double listNaturalHeight)
    {
        bool compare = _chart?.IsCompare == true;
        var chart = _chart?.IsVisible != true ? ChartFitState.Hidden
            : _chart.IsExpanded ? ChartFitState.Expanded
            : ChartFitState.Collapsed;

        return new ContentFitInput(
            FixedHeight: fixedHeight,
            ListNaturalHeight: listNaturalHeight,
            Chart: chart,
            ChartCompactHeight: _chartCompactHeight,
            ChartPreferredHeight: MainLayout.ChartPreferredHeight(compare),
            ChartMinimumHeight: MainLayout.ChartMinimumHeight(compare),
            ExpandedMinimumClientHeight: MainLayout.ShortViewHeight);
    }

    /// <summary>
    /// Header-only height of the chart card, gap above included: measured on the card while it is sized by its content
    /// (collapsed or header only), otherwise from its laid out header (follows the Windows text scale, R1); the default
    /// stays until the card was laid out once.
    /// </summary>
    private void RefreshChartCompactHeight()
    {
        if (ChartView.Visibility != Visibility.Visible) return;
        if (!_chartFills && ChartView.ActualHeight > 0)
            _chartCompactHeight = ChartView.ActualHeight + ChartView.Margin.Top;
        else if (ChartView.HeaderOnlyHeight is var header and > 0)
            _chartCompactHeight = header + ChartView.Margin.Top;
    }

    // Last state that gave a fit request: Quote changes raise IsVisible again (another selected currency) and must not
    // undo a manual height resize.
    private (bool Visible, bool Expanded, bool Compare) _chartFitState;
    private (int Rows, bool Notice) _favoritesFitState;

    /// <summary><c>Initialize</c>: current chart and rows state, so only later real changes request a fit.</summary>
    private void SeedContentFitState()
    {
        if (_chart is { } chart) _chartFitState = (chart.IsVisible, chart.IsExpanded, chart.IsCompare);
        if (_favorites is { } favorites) _favoritesFitState = (favorites.RowCount, favorites.HasNotice);
    }

    /// <summary>Remembers the chart state; true when it differs from the last one (a fit is needed).</summary>
    private bool RememberChartFitState(bool visible, bool expanded, bool compare)
    {
        var state = (visible, expanded, compare);
        if (_chartFitState == state) return false;
        _chartFitState = state;
        return true;
    }

    /// <summary>Remembers the rows state; true when it differs from the last one (a fit is needed).</summary>
    private bool RememberFavoritesFitState(int rows, bool notice)
    {
        var state = (rows, notice);
        if (_favoritesFitState == state) return false;
        _favoritesFitState = state;
        return true;
    }

    private void RequestContentFit()
    {
        if (_viewModel is null) return;

        // A window resize closes open popups (Settings, picker, menus, history): toggling "Show chart" in Settings must
        // not close the panel. The fit waits until every popup of this window is closed.
        if (HasOpenPopup())
        {
            StartDeferredFitTimer();
            return;
        }
        ContentHeightChanged?.Invoke(this, EventArgs.Empty);
    }

    private DispatcherQueueTimer? _deferredFitTimer;

    private bool HasOpenPopup() =>
        XamlRoot is { } root && VisualTreeHelper.GetOpenPopupsForXamlRoot(root).Count > 0;

    private void StartDeferredFitTimer()
    {
        if (_deferredFitTimer is null)
        {
            _deferredFitTimer = DispatcherQueue.CreateTimer();
            _deferredFitTimer.Interval = TimeSpan.FromMilliseconds(300);
            _deferredFitTimer.Tick += OnDeferredFitTick;
        }
        if (!_deferredFitTimer.IsRunning) _deferredFitTimer.Start();
    }

    private void OnDeferredFitTick(DispatcherQueueTimer sender, object args)
    {
        if (HasOpenPopup()) return;
        sender.Stop();
        RequestContentFit();
    }

    /// <summary>Startup: first fit once the view is laid out.</summary>
    private void OnContentFitLoaded(object sender, RoutedEventArgs e) => RequestContentFit();

    private void OnNoticeHeightChanged(object? sender, EventArgs e)
    {
        UpdateLayoutRows();
        RequestContentFit();
    }
}
