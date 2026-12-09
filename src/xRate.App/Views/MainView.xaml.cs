using System;
using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using xRate.App.Services;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Rating;
using xRate.Presentation.ViewModels;

namespace xRate.App.Views;

/// <summary>
/// V2 main screen: assembles <see cref="SourceCard"/>, <see cref="FavoritesSection"/>, <see cref="ChartCard"/>
/// and <see cref="SyncFooter"/>, hosts the currency picker and the settings in flyouts, the "Copied" toast and the
/// live region of the announcer. Call <see cref="Initialize"/> once after creation.
/// <see cref="AttachAlerts"/> (settings section, "Create alert…" editor anchored to the row).
/// Rate context bar (fee / past date pills), <see cref="AttachConversionTools"/> (history, fees, custom
/// rates, backup); see MainView.ConversionTools.cs.
/// Code-behind: wiring of the views, flyouts, F5 / Ctrl+R, and the vertical layout (<see cref="MainLayout"/>).
/// Natural heights for the window fitted to its content, see MainView.ContentFit.cs; settings flyout height, see
/// MainView.SettingsFlyout.cs.
/// </summary>
public sealed partial class MainView : UserControl
{
    // Header-only chart card height (gap above included) until it is measured.
    // 96 -> 138, the range selector has its own row under the header.
    // Back to 96, the range row is hidden with the plot (collapsed or header only).
    private const double DefaultChartCompactHeight = 96;

    private MainViewModel? _viewModel;
    private CurrencyPickerSession? _picker;
    private ChartViewModel? _chart;
    private FavoritesViewModel? _favorites;
    private LiveRegionAnnouncer? _announcer;
    private RatingPromptViewModel? _ratingPrompt;
    private AlertsViewModel? _alerts;
    private double _chartCompactHeight = DefaultChartCompactHeight;
    private bool _chartFills = true;
    private bool _chartFixed;

    public MainView()
    {
        InitializeComponent();
        FooterView.SettingsFlyout = SettingsFlyout;
        InitializeRateContext();
        InitializeContentFit();
        InitializeWheelChaining();
        // The body row follows the view height even while BodyGrid keeps a larger desired height (BodyRoomHeight).
        SizeChanged += OnLayoutInputChanged;
        Unloaded += OnUnloaded;
    }

    /// <summary>Main screen ViewModel (compiled x:Bind of the toast, chart visibility and picker message).</summary>
    public MainViewModel? ViewModel => _viewModel;

    /// <summary>Invisible live region of the screen (announcer target while the main window is the active one).</summary>
    public TextBlock LiveRegion => LiveRegionText;

    /// <summary>
    /// Binds the screen: ViewModels of the views, real interface texts, live region of <paramref name="announcer"/>.
    /// </summary>
    public void Initialize(MainViewModel viewModel, IAppTexts texts, LiveRegionAnnouncer announcer) =>
        Initialize(viewModel, texts, announcer, viewModel?.Settings, ratingPrompt: null);

    /// <summary>
    /// Same, with the settings panel bound to <paramref name="settings"/> (null: no panel content) and the rating
    /// prompt <paramref name="ratingPrompt"/> at the top of the screen (null: none).
    /// </summary>
    public void Initialize(
        MainViewModel viewModel,
        IAppTexts texts,
        LiveRegionAnnouncer announcer,
        SettingsViewModel? settings,
        RatingPromptViewModel? ratingPrompt)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(announcer);
        if (_viewModel is not null) throw new InvalidOperationException("MainView is already initialized.");

        _viewModel = viewModel;
        _announcer = announcer;
        announcer.Attach(LiveRegionText);

        SourceCardView.ViewModel = viewModel.Source;
        SourceCardView.DefaultPair = viewModel.DefaultPair;

        FavoritesView.Texts = texts;
        FavoritesView.ViewModel = viewModel.Favorites;

        ChartView.Texts = texts;
        ChartView.ViewModel = viewModel.Chart;

        FooterView.ViewModel = viewModel.Sync;
        SettingsPanelView.ViewModel = settings;
        SettingsPanelView.Texts = texts;
        AttachRateContext(texts);

        _ratingPrompt = ratingPrompt;
        if (_ratingPrompt is not null)
        {
            RatingPromptView.ViewModel = _ratingPrompt;
            _ratingPrompt.PropertyChanged += OnRatingPromptPropertyChanged;
            UpdateRatingPromptVisibility();
        }

        _picker = viewModel.Picker;
        if (_picker is not null)
        {
            PickerView.Texts = texts;
            PickerView.ViewModel = _picker.Picker;
            _picker.Closed += OnPickerSessionClosed;
        }

        _favorites = viewModel.Favorites;
        _favorites.PropertyChanged += OnFavoritesPropertyChanged;
        _chart = viewModel.Chart;
        if (_chart is not null) _chart.PropertyChanged += OnChartPropertyChanged;
        SeedContentFitState();

        Bindings.Update();
        UpdateLayoutRows();
    }

    /// <summary>
    /// Rate alerts of the settings section and of "Create alert…" in the favorite menu (editor in a flyout
    /// anchored to the row). Call once, after <c>Initialize</c>.
    /// </summary>
    public void AttachAlerts(AlertsViewModel alerts)
    {
        ArgumentNullException.ThrowIfNull(alerts);
        if (_favorites is null) throw new InvalidOperationException("MainView.Initialize must run before AttachAlerts.");
        if (_alerts is not null) throw new InvalidOperationException("MainView alerts are already attached.");

        _alerts = alerts;
        SettingsPanelView.Alerts = alerts;
        _favorites.CreateAlertRequested += OnCreateAlertRequested;
    }

    /// <summary>
    /// "Language" settings section (owned and disposed by the window coordinator). Call once, after
    /// <c>Initialize</c>.
    /// </summary>
    public void AttachLanguage(LanguageViewModel language)
    {
        ArgumentNullException.ThrowIfNull(language);
        if (SettingsPanelView.LanguageSettings is not null) throw new InvalidOperationException("MainView language is already attached.");
        SettingsPanelView.LanguageSettings = language;
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_favorites is not null) _favorites.CreateAlertRequested -= OnCreateAlertRequested;
        DetachConversionTools();
        DetachSettingsRoot();
        // The window is closing (the view is never reparented): stop following the ViewModels.
        if (_picker is not null) _picker.Closed -= OnPickerSessionClosed;
        if (_favorites is not null) _favorites.PropertyChanged -= OnFavoritesPropertyChanged;
        if (_chart is not null) _chart.PropertyChanged -= OnChartPropertyChanged;
        if (_ratingPrompt is not null) _ratingPrompt.PropertyChanged -= OnRatingPromptPropertyChanged;
        _announcer?.Attach(null);
    }

    // ---------- Rating prompt ----------

    private void OnRatingPromptPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(RatingPromptViewModel.IsOpen) or null or "") UpdateRatingPromptVisibility();
    }

    /// <summary>Collapsed with its margin while closed: the screen keeps the layout of the design.</summary>
    private void UpdateRatingPromptVisibility()
    {
        var visibility = _ratingPrompt?.IsOpen == true ? Visibility.Visible : Visibility.Collapsed;
        if (RatingPromptView.Visibility == visibility) return;
        RatingPromptView.Visibility = visibility;
        // The prompt adds (or frees) height above the body.
        RequestContentFit();
    }

    // ---------- Currency picker ----------

    private void OnSourceCurrencyPickRequested(SourceCard sender, FrameworkElement anchor)
    {
        if (_picker is null) return;
        _picker.OpenForSource();
        ShowPicker(anchor, FlyoutPlacementMode.BottomEdgeAlignedLeft);
    }

    private void OnAddRequested(object? sender, EventArgs e)
    {
        if (_picker is null) return;
        // Full list: the picker still opens, with the limit message (announced by the session).
        _picker.OpenForAdd();
        ShowPicker(FavoritesView.AddAnchor, FlyoutPlacementMode.BottomEdgeAlignedRight);
    }

    private void ShowPicker(FrameworkElement anchor, FlyoutPlacementMode placement) =>
        PickerFlyout.ShowAt(anchor, new FlyoutShowOptions { Placement = placement });

    private void OnPickerFlyoutOpened(object? sender, object e) =>
        // Flyout content is laid out after Opened: focus on the next dispatcher turn.
        DispatcherQueue.TryEnqueue(() => PickerView.FocusSearch());

    /// <summary>Light dismiss or Hide: the session closes too (no-op when the choice already closed it).</summary>
    private void OnPickerFlyoutClosed(object? sender, object e) => _picker?.Close();

    /// <summary>Escape in the picker.</summary>
    private void OnPickerCloseRequested(object? sender, EventArgs e) => _picker?.Close();

    /// <summary>Currency chosen or <see cref="CurrencyPickerSession.Close"/>: the flyout closes.</summary>
    private void OnPickerSessionClosed(object? sender, EventArgs e)
    {
        if (PickerFlyout.IsOpen) PickerFlyout.Hide();
    }

    // ---------- Rate alerts ----------

    /// <summary>"Create alert…" of a row: editor for source → row currency, in a flyout anchored to the row.</summary>
    private void OnCreateAlertRequested(FavoriteRowViewModel row)
    {
        // The row menu is still closing: open the editor flyout on the next dispatcher turn.
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_alerts?.BeginCreate(row.Code) is not { } editor) return;
            AlertEditorPresenter.Show(FindRowContainer(row) ?? FavoritesView, editor);
        });
    }

    /// <summary>List item that shows <paramref name="row"/>; null when it is not realized.</summary>
    private FrameworkElement? FindRowContainer(FavoriteRowViewModel row) =>
        FindDescendant<ListView>(FavoritesView)?.ContainerFromItem(row) as FrameworkElement;

    private static T? FindDescendant<T>(DependencyObject root) where T : DependencyObject
    {
        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match) return match;
            if (FindDescendant<T>(child) is { } nested) return nested;
        }
        return null;
    }

    // ---------- Keyboard ----------

    private void OnRefreshAcceleratorInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        var command = _viewModel?.Sync.RefreshCommand;
        if (command is not null && command.CanExecute(null)) command.Execute(null);
    }

    // ---------- Layout ----------

    private void OnLayoutInputChanged(object sender, SizeChangedEventArgs e) => UpdateLayoutRows();

    /// <summary>
    /// Fixed part of the body (source card, context bar) laid out with a new size: relayout, and a content fit only when
    /// its height really changed (a width-only change never re-fits the window height).
    /// </summary>
    private void OnFixedPartSizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateLayoutRows();
        if (e.NewSize.Height != e.PreviousSize.Height) RequestContentFit();
    }

    private void OnChartSizeChanged(object sender, SizeChangedEventArgs e)
    {
        // Collapsed: measured card; expanded: its laid out header (RefreshChartCompactHeight).
        if (e.NewSize.Height > 0) RefreshChartCompactHeight();
        UpdateLayoutRows();
    }

    private void OnFavoritesPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // RowCount: temporaries + favorites (every displayed row); HasNotice: limit message under the list.
        if (e.PropertyName is nameof(FavoritesViewModel.RowCount) or nameof(FavoritesViewModel.Count)
            or nameof(FavoritesViewModel.HasNotice) or null or "")
        {
            UpdateLayoutRows();
            if (_favorites is { } favorites && RememberFavoritesFitState(favorites.RowCount, favorites.HasNotice))
                RequestContentFit();
        }
    }

    private void OnChartPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Compare mode has its own minimum height (MainLayout.CompareChartMinHeight).
        if (e.PropertyName is nameof(ChartViewModel.IsVisible) or nameof(ChartViewModel.IsExpanded)
            or nameof(ChartViewModel.IsCompare) or null or "")
        {
            UpdateLayoutRows();
            // IsVisible is also raised by every Quote change (another selected currency): fit only on a real change,
            // so a manual height resize survives selections.
            if (_chart is { } chart && RememberChartFitState(chart.IsVisible, chart.IsExpanded, chart.IsCompare))
                RequestContentFit();
        }
    }

    /// <summary>Applies <see cref="MainLayout.Compute"/> to the body rows; assignments only on change (no layout loop).</summary>
    private void UpdateLayoutRows()
    {
        // Not BodyGrid.ActualHeight: its height is set below, a 0 there would never come back.
        if (_viewModel is null || ActualHeight <= 0 || BodyScroller.ActualHeight <= 0) return;

        var layout = MainLayout.Compute(
            availableHeight: AvailableBodyHeight(),
            rowCount: _viewModel.Favorites.RowCount,
            chartVisible: _chart?.IsVisible == true,
            chartExpanded: _chart?.IsExpanded == true,
            chartCompactHeight: _chartCompactHeight,
            chartCompare: _chart?.IsCompare == true,
            noticeHeight: FavoritesView.NoticeHeight);

        _chartFills = layout.ChartFills;
        bool fixedChart = layout.ChartHeight > 0;
        _chartFixed = fixedChart;

        SetRowHeight(FavoritesRow, new GridLength(Math.Round(layout.FavoritesHeight)));
        SetRowHeight(ChartRow, layout.ChartFills ? new GridLength(1, GridUnitType.Star)
            : fixedChart ? new GridLength(Math.Ceiling(layout.ChartHeight)) : GridLength.Auto);
        SetRowHeight(FillerRow, layout.ChartFills || fixedChart ? new GridLength(0) : new GridLength(1, GridUnitType.Star));

        // Inside the scroller the body gets an unbounded height: it is sized to the viewport (star rows as before).
        // When the list and the chart minimum don't fit, it is sized to its fixed rows (rounded up, nothing clipped)
        // and scrolls.
        double bodyHeight = layout.Overflow > 0
            ? Math.Ceiling(BodyRoomHeight() - AvailableBodyHeight() + Math.Round(layout.FavoritesHeight) + Math.Ceiling(layout.ChartHeight))
            : Math.Max(1, Math.Floor(BodyRoomHeight()));
        if (double.IsNaN(BodyGrid.Height) || Math.Abs(BodyGrid.Height - bodyHeight) >= 0.5) BodyGrid.Height = bodyHeight;
    }

    /// <summary>Height left for favorites + chart: body minus its paddings, the source card and the context bar.</summary>
    private double AvailableBodyHeight() =>
        BodyRoomHeight() - BodyGrid.Padding.Top - BodyGrid.Padding.Bottom
        - SourceCardView.ActualHeight - SourceCardView.Margin.Top - SourceCardView.Margin.Bottom
        - ContextBarHeight();

    /// <summary>
    /// Height the body row really gets: the view minus the rating prompt and footer rows. Not
    /// <c>BodyGrid.ActualHeight</c>: an element arranged in less than its desired height keeps its desired height
    /// (clipped), so once the favorites row was sized for a taller window the body would never report the smaller
    /// window and the list would neither shrink nor scroll (UI scenario 05-resize at the minimum size).
    /// </summary>
    private double BodyRoomHeight() =>
        Math.Max(0, ActualHeight - PromptRow.ActualHeight - FooterRow.ActualHeight);

    private static void SetRowHeight(RowDefinition row, GridLength height)
    {
        if (row.Height != height) row.Height = height;
    }

    // ---------- x:Bind functions ----------

    internal static Visibility VisibleIf(bool value) => value ? Visibility.Visible : Visibility.Collapsed;
}
