using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using System;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Graphics;
using xRate.App.Hosting;
using xRate.App.Services;
using xRate.App.Windowing;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Rating;
using xRate.Presentation.ViewModels;
using xRate.Presentation.Windowing;

namespace xRate.App;

/// <summary>
/// Main window shell: sizing and saved placement, custom title bar, Mica, theme (<see cref="AppearanceBinder"/>),
/// hosting of the v2 screen (<see cref="Views.MainView"/>), activation refresh and "synced N min ago" timer.
/// "Compact mode" button in the title bar (outside the drag area: Passthrough region), rating prompt.
/// Height fitted to the content (<see cref="ContentHeightFitter"/>), except after <see cref="ResizeTo"/>.
/// The window lifecycle (hide on X, exit, preferences flush) belongs to <see cref="WindowCoordinator"/>.
/// The v1.1 interface is kept unchanged in <see cref="Views.Legacy.V1MainView"/> (compiled, not displayed).
/// </summary>
public sealed partial class MainWindow : Window, IModalHeightHost
{
    // System caption buttons of the main window: minimize, maximize, close.
    private const int CaptionButtonCount = 3;

    private readonly AppHost _host;
    private readonly MainViewModel _viewModel;
    private readonly SyncRefreshTimer _syncTimer;
    private readonly AppearanceBinder? _appearanceBinder;
    private WindowSizer? _windowSizer;
    private WindowPlacementTracker? _placementTracker;
    private ContentHeightFitter? _contentFitter;
    private XamlRoot? _titleBarXamlRoot;
    private RectInt32? _compactButtonRegion;
    private bool _isClosed;

    /// <summary>Main window with the user's default pair store, the settings and no rating prompt of the main ViewModel.</summary>
    public MainWindow()
        : this(new DefaultPairStore(), settings: null, ratingPrompt: null)
    {
    }

    /// <param name="defaultPairs">Default pair store (<see cref="DemoDefaultPairStore"/> in demo).</param>
    /// <param name="settings">Settings panel ViewModel (with the shortcut controller), handed to the main ViewModel (single
    /// instance, disposed with it); null: built by the main ViewModel.</param>
    /// <param name="ratingPrompt">Rating prompt shown at the top of the screen; null: none.</param>
    public MainWindow(IDefaultPairStore defaultPairs, SettingsViewModel? settings, RatingPromptViewModel? ratingPrompt)
    {
        ArgumentNullException.ThrowIfNull(defaultPairs);
        _host = AppHost.Current ?? throw new InvalidOperationException("AppHost.Create must run before MainWindow.");

        this.InitializeComponent();
        SetupWindow();

        // File dialogs owned by this window (CSV export of the chart, settings backup).
        FileDialogs = new FileDialogs(() => WinRT.Interop.WindowNative.GetWindowHandle(this));
        _viewModel = MainViewModelFactory.Create(_host, defaultPairs, settings, FileDialogs);
        Settings = _viewModel.Settings;
        MainScreen.Initialize(_viewModel, _host.Texts, _host.Announcer, Settings, ratingPrompt);
        // Window height fitted to the content (rows, chart state), from the first layout on.
        if (_windowSizer is not null) _contentFitter = new ContentHeightFitter(this, MainScreen, AppTitleBar, _windowSizer);
        // The settings flyout grows a window shorter than its minimum room (see MainView.SettingsFlyout.cs).
        MainScreen.HeightHost = this;
        // No saved placement (fresh install): the hidden window takes an estimated fitted height before it is first shown,
        // so it does not appear at the 744 px default and then shrink. A saved placement keeps its (previously fitted)
        // height; demo --size (ResizeTo, after this constructor) still wins.
        if (_host.Core.Preferences.Current.MainPlacement is null) _contentFitter?.ApplyInitialEstimate(MainScreen.EstimateContent());
        SetupCompactModeButton(_host.Texts);

        // Theme + accent (caption buttons included) from the settings, followed on every change.
        if (Settings is { } effectiveSettings)
        {
            _appearanceBinder = new AppearanceBinder(_host.Appearance, effectiveSettings, this);
        }
        else
        {
            var prefs = _host.Core.Preferences.Current;
            _host.Appearance.Register(this);
            _host.Appearance.Apply(prefs.Theme, prefs.UseWindowsAccent);
        }

        _syncTimer = new SyncRefreshTimer(DispatcherQueue, _viewModel.Sync.Update);
        _syncTimer.Start();
        UpdateSyncTimer();

        this.Activated += MainWindow_Activated;
        AppWindow.Changed += AppWindow_Changed;
        this.Closed += MainWindow_Closed;
    }

    /// <summary>"Compact mode" button of the title bar.</summary>
    public event EventHandler? CompactModeRequested;

    /// <summary>Main screen ViewModel.</summary>
    public MainViewModel ViewModel => _viewModel;

    /// <summary>Settings shown in the panel (the one given to the constructor, otherwise the main ViewModel's).</summary>
    public SettingsViewModel? Settings { get; }

    /// <summary>Open / save dialogs owned by this window (chart CSV export, settings backup).</summary>
    public IFileDialogs FileDialogs { get; }

    /// <summary>The v2 screen (live region, XamlRoot for dialogs).</summary>
    public Views.MainView Screen => MainScreen;

    /// <summary>A favorite row is being edited (the rating prompt waits).</summary>
    public bool IsEditing => !_isClosed && _viewModel.Favorites.IsEditing;

    /// <summary>Saves the pending placement now (before hiding / the preferences flush).</summary>
    public Task FlushPlacementAsync() => _placementTracker?.FlushAsync() ?? Task.CompletedTask;

    /// <summary>
    /// A modal dialog needs a client area at least <paramref name="clientHeight"/> logical pixels tall: the window grows
    /// (within the work area) and keeps that height until <see cref="ReleaseMinimumClientHeight"/>. Nothing after
    /// <see cref="ResizeTo"/> (fixed size).
    /// </summary>
    public void HoldMinimumClientHeight(double clientHeight)
    {
        if (!_isClosed) _contentFitter?.HoldMinimumClientHeight(clientHeight);
    }

    /// <summary>Ends <see cref="HoldMinimumClientHeight"/>: the height is fitted to the content again.</summary>
    public void ReleaseMinimumClientHeight()
    {
        if (!_isClosed) _contentFitter?.ReleaseMinimumClientHeight();
    }

    /// <summary>
    /// Resizes to <paramref name="width"/> × <paramref name="height"/> logical pixels, centered on the primary screen
    /// (demo <c>--size</c>; the minimum size of <see cref="WindowSizeSpec.Main"/> still applies). The height is no longer
    /// fitted to the content afterwards (fixed size for Store captures).
    /// </summary>
    public void ResizeTo(int width, int height)
    {
        if (_isClosed || width <= 0 || height <= 0) return;
        if (_contentFitter is not null) _contentFitter.IsEnabled = false;
        double scale = _windowSizer?.Scale ?? 1.0;
        var workArea = DisplayArea.Primary is { } primary
            ? new ScreenRect(primary.WorkArea.X, primary.WorkArea.Y, primary.WorkArea.Width, primary.WorkArea.Height)
            : default;
        var rect = PlacementCalculator.CenteredDefault(workArea, scale, new WindowSizeSpec(width, height, width, height));
        AppWindow.MoveAndResize(new RectInt32(rect.X, rect.Y, rect.Width, rect.Height));
    }

    private void SetupWindow()
    {
        var prefs = _host.Core.Preferences.Current;

        // Minimum size + saved placement (or default size centered), then placement saved through the shared updater.
        _windowSizer = new WindowSizer(this, WindowSizeSpec.Main);
        _windowSizer.ApplyInitialPlacement(prefs.MainPlacement);

        var updater = _host.PreferencesUpdater;
        _placementTracker = new WindowPlacementTracker(this, placement => updater.UpdateAsync(p => p.MainPlacement = placement));
        _placementTracker.SetKnownPlacement(prefs.MainPlacement);

        this.ExtendsContentIntoTitleBar = true;
        this.SetTitleBar(AppTitleBar);
    }

    private void SetupCompactModeButton(IAppTexts texts)
    {
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(CompactModeButton, texts.CompactMode);
        Microsoft.UI.Xaml.Controls.ToolTipService.SetToolTip(CompactModeButton, texts.CompactMode);

        AppTitleBar.Loaded += OnTitleBarLayoutChanged;
        AppTitleBar.SizeChanged += OnTitleBarLayoutChanged;
        CompactModeButton.SizeChanged += OnTitleBarLayoutChanged;
        CompactModeButton.LayoutUpdated += OnCompactButtonLayoutUpdated;
    }

    private void OnCompactModeClick(object sender, RoutedEventArgs e) => CompactModeRequested?.Invoke(this, EventArgs.Empty);

    private void OnTitleBarLayoutChanged(object sender, RoutedEventArgs e) => UpdateTitleBarRegions();

    /// <summary>
    /// The button can move without any size change: reserving the caption buttons width shifts it to the left on the next
    /// layout pass. Without this, minimizing then restoring the window (the reserved width goes through 0) left the region
    /// over the close button, which then ignored the mouse.
    /// </summary>
    private void OnCompactButtonLayoutUpdated(object? sender, object e)
    {
        if (_isClosed || CompactButtonBounds() is not { } rect || rect == _compactButtonRegion) return;
        SetCompactButtonRegion(rect);
    }

    private void OnTitleBarXamlRootChanged(XamlRoot sender, XamlRootChangedEventArgs args) => UpdateTitleBarRegions();

    /// <summary>
    /// Reserves the caption buttons width and makes the "Compact mode" button clickable (Passthrough region in
    /// physical pixels, recomputed on size and DPI changes).
    /// </summary>
    private void UpdateTitleBarRegions()
    {
        if (_isClosed || AppTitleBar.XamlRoot is not { } xamlRoot) return;
        if (!ReferenceEquals(_titleBarXamlRoot, xamlRoot))
        {
            if (_titleBarXamlRoot is not null) _titleBarXamlRoot.Changed -= OnTitleBarXamlRootChanged;
            _titleBarXamlRoot = xamlRoot;
            _titleBarXamlRoot.Changed += OnTitleBarXamlRootChanged;
        }

        double scale = xamlRoot.RasterizationScale;
        if (scale <= 0) scale = 1.0;

        // Minimized or being restored: Windows reports no caption buttons (inset 0) for a while. Applying it would move the
        // "Compact mode" button, and its passthrough region, over the close button; the last layout is kept instead.
        if (AppWindow.TitleBar.RightInset <= 0) return;

        // Tolerance: XAML keeps the width as a float, a fractional inset would be written again on every call.
        double inset = AppWindow.TitleBar.RightInset / scale;
        var current = CaptionButtonsColumn.Width;
        if (!current.IsAbsolute || Math.Abs(current.Value - inset) > 0.01) CaptionButtonsColumn.Width = new GridLength(inset);
        MatchCaptionButtonSize(scale);

        if (CompactButtonBounds() is { } rect) SetCompactButtonRegion(rect);
    }

    /// <summary>Current bounds of the "Compact mode" button in physical pixels; null before its first layout.</summary>
    private RectInt32? CompactButtonBounds()
    {
        if (CompactModeButton.XamlRoot is not { } xamlRoot) return null;
        if (CompactModeButton.ActualWidth <= 0 || CompactModeButton.ActualHeight <= 0) return null;
        double scale = xamlRoot.RasterizationScale;
        if (scale <= 0) scale = 1.0;
        var bounds = CompactModeButton.TransformToVisual(null)
            .TransformBounds(new Rect(0, 0, CompactModeButton.ActualWidth, CompactModeButton.ActualHeight));
        return new RectInt32(
            (int)Math.Round(bounds.X * scale),
            (int)Math.Round(bounds.Y * scale),
            (int)Math.Round(bounds.Width * scale),
            (int)Math.Round(bounds.Height * scale));
    }

    private void SetCompactButtonRegion(RectInt32 rect)
    {
        _compactButtonRegion = rect;
        InputNonClientPointerSource.GetForWindowId(AppWindow.Id).SetRegionRects(NonClientRegionKind.Passthrough, [rect]);
    }

    /// <summary>
    /// The "Compact mode" button takes the size of one system caption button (height of the caption buttons, a third of
    /// their width: minimize, maximize, close), so it lines up with them; the style keeps 46×32 until they are known.
    /// </summary>
    private void MatchCaptionButtonSize(double scale)
    {
        var titleBar = AppWindow.TitleBar;
        if (titleBar.Height > 0)
        {
            double height = Math.Round(titleBar.Height / scale);
            if (CompactModeButton.Height != height) CompactModeButton.Height = height;
        }
        if (titleBar.RightInset > 0)
        {
            double width = Math.Round(titleBar.RightInset / scale / CaptionButtonCount);
            if (CompactModeButton.Width != width) CompactModeButton.Width = width;
        }
    }

    private void MainWindow_Activated(object sender, WindowActivatedEventArgs args)
    {
        if (_isClosed) return;
        // Inactive window: dimmed wordmark.
        var deactivated = args.WindowActivationState == WindowActivationState.Deactivated;
        AppTitleText.Style = deactivated
            ? (Style)RootGrid.Resources["BrandWordmarkInactiveStyle"]
            : (Style)Application.Current.Resources["BrandWordmarkStyle"];
        if (deactivated) return;
        // Re-reads settings.json (the extension may have rewritten it), refreshes if stale; never throws.
        _ = _viewModel.OnActivatedAsync();
    }

    private void AppWindow_Changed(AppWindow sender, AppWindowChangedEventArgs args)
    {
        UpdateSyncTimer();
        if (!args.DidSizeChange && !args.DidPresenterChange) return;
        UpdateTitleBarRegions();
        // The caption buttons width can be published after this event (restore): read it again once the change is done.
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, UpdateTitleBarRegions);
    }

    /// <summary>"synced N min ago" ticks only while the window is shown and not minimized.</summary>
    private void UpdateSyncTimer()
    {
        if (_isClosed) return;
        bool isMinimized = AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized };
        _syncTimer.SetVisible(AppWindow.IsVisible && !isMinimized);
    }

    private void MainWindow_Closed(object sender, WindowEventArgs args)
    {
        _isClosed = true;
        _contentFitter?.Dispose();
        this.Activated -= MainWindow_Activated;
        AppWindow.Changed -= AppWindow_Changed;
        AppTitleBar.Loaded -= OnTitleBarLayoutChanged;
        AppTitleBar.SizeChanged -= OnTitleBarLayoutChanged;
        CompactModeButton.SizeChanged -= OnTitleBarLayoutChanged;
        CompactModeButton.LayoutUpdated -= OnCompactButtonLayoutUpdated;
        if (_titleBarXamlRoot is not null) _titleBarXamlRoot.Changed -= OnTitleBarXamlRootChanged;
        _syncTimer.Dispose();
        _appearanceBinder?.Dispose();
        _viewModel.Dispose();
    }
}
