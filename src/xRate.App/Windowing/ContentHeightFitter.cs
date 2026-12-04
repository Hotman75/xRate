using System;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;
using xRate.App.Interop;
using xRate.App.Views;
using xRate.Presentation.Windowing;

namespace xRate.App.Windowing;

/// <summary>
/// Fits the main window height to its content. On <see cref="MainView.ContentHeightChanged"/>
/// (coalesced on the dispatcher), measures the view after a layout pass, applies <see cref="ContentFitCalculator"/>
/// (physical pixels, scale of the window) and resizes the window keeping its width and top edge (moved up when its
/// bottom would leave the work area).
/// Never while maximized, minimized or snapped / arranged, nor while hidden: the fit is kept pending and runs when the
/// window is restored, resized or shown again. <see cref="IsEnabled"/> false (demo <c>--size</c>): never (fixed size
/// Store captures).
/// Startup: <see cref="ApplyInitialEstimate"/> sizes the still hidden window from an estimate, and the first real fit
/// runs synchronously when the view is loaded (before its first frame), so the window does not visibly jump.
/// Window size changes never trigger a fit by themselves (manual resizing stays free, no loop); a change under
/// <see cref="ContentFitCalculator.Tolerance"/> is ignored. The saved placement follows through WindowPlacementTracker.
/// <see cref="HoldMinimumClientHeight"/>: a modal dialog (welcome) taller than the fitted window keeps the window at least
/// that tall until <see cref="ReleaseMinimumClientHeight"/>, then the window is fitted to its content again.
/// UI thread only.
/// </summary>
public sealed class ContentHeightFitter : IDisposable
{
    private readonly Window _window;
    private readonly MainView _view;
    private readonly FrameworkElement _titleBar;
    private readonly WindowSizer _sizer;
    private bool _queued;
    private bool _pending;
    private bool _disposed;
    private bool _retryAllowed = true;
    private bool _retryArmed;
    private double _heldClientHeight;

    /// <param name="window">Main window.</param>
    /// <param name="view">Main screen hosted under <paramref name="titleBar"/>.</param>
    /// <param name="titleBar">Custom title bar (its height is added to the view's).</param>
    /// <param name="sizer">Sizer of the window (scale, minimum size).</param>
    public ContentHeightFitter(Window window, MainView view, FrameworkElement titleBar, WindowSizer sizer)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
        _view = view ?? throw new ArgumentNullException(nameof(view));
        _titleBar = titleBar ?? throw new ArgumentNullException(nameof(titleBar));
        _sizer = sizer ?? throw new ArgumentNullException(nameof(sizer));

        _view.ContentHeightChanged += OnContentHeightChanged;
        _view.Loaded += OnViewLoaded;
        _window.AppWindow.Changed += OnAppWindowChanged;
    }

    /// <summary>False: the window keeps its size (demo <c>--size</c>).</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>Fits the window on the next dispatcher turn (several requests in a row give one fit).</summary>
    public void Schedule()
    {
        if (_disposed || !IsEnabled || _queued) return;
        _queued = _window.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, Fit);
    }

    /// <summary>
    /// Keeps the client area at least <paramref name="clientHeight"/> logical pixels tall (clamped to the work area) until
    /// <see cref="ReleaseMinimumClientHeight"/>: grows the window now when it is shorter, and every fit honours it
    /// meanwhile. Never shrinks the window. Calls the window directly: not deferred by open popups (the dialog itself is
    /// one). Ignored when disabled (demo <c>--size</c>: fixed size). While hidden, maximized, minimized or arranged,
    /// applied by the next fit (window shown, restored or resized).
    /// </summary>
    public void HoldMinimumClientHeight(double clientHeight)
    {
        if (_disposed || !IsEnabled || !double.IsFinite(clientHeight) || clientHeight <= 0) return;
        _heldClientHeight = clientHeight;

        var appWindow = _window.AppWindow;
        if (!CanResize(appWindow))
        {
            _pending = true;
            return;
        }
        var current = CurrentRect(appWindow);
        var target = DialogFitCalculator.EnsureClientHeight(
            current, ReadWorkArea(appWindow), _sizer.Scale, current.Height - appWindow.ClientSize.Height, clientHeight);
        if (ContentFitCalculator.IsSignificantChange(current, target))
            appWindow.MoveAndResize(new RectInt32(target.X, target.Y, target.Width, target.Height));
    }

    /// <summary>Ends <see cref="HoldMinimumClientHeight"/>: the window is fitted to its content again.</summary>
    public void ReleaseMinimumClientHeight()
    {
        if (_heldClientHeight <= 0) return;
        _heldClientHeight = 0;
        Schedule();
    }

    /// <summary>
    /// Startup, window still hidden (the view is not laid out yet): sizes the window from <paramref name="estimate"/>
    /// (<see cref="MainView.EstimateContent"/>, title bar excluded) so it is shown close to its fitted height; the real
    /// fit corrects it once the view is loaded. Ignored when disabled or maximized / minimized.
    /// </summary>
    public void ApplyInitialEstimate(ContentFitInput? estimate)
    {
        if (_disposed || !IsEnabled || estimate is null) return;
        var appWindow = _window.AppWindow;
        if (appWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Maximized or OverlappedPresenterState.Minimized })
            return;
        Resize(appWindow, estimate, MainLayout.TitleBarHeight);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _view.ContentHeightChanged -= OnContentHeightChanged;
        _view.Loaded -= OnViewLoaded;
        _window.AppWindow.Changed -= OnAppWindowChanged;
        DisarmRetry();
    }

    private void OnContentHeightChanged(object? sender, EventArgs e)
    {
        // A new content change allows one more "measured too early" retry (see ArmRetry).
        _retryAllowed = true;
        Schedule();
    }

    /// <summary>First layout: fit right away, before the first frame of the view (no visible jump at startup).</summary>
    private void OnViewLoaded(object sender, RoutedEventArgs e)
    {
        _view.Loaded -= OnViewLoaded;
        Fit();
    }

    private void OnAppWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
    {
        // A fit skipped while hidden, maximized, minimized or snapped runs once the window is shown, restored or resized
        // (restoring from maximized may only report a size change). Only while a fit is pending: no loop.
        if (_pending && (args.DidVisibilityChange || args.DidPresenterChange || args.DidSizeChange)) Schedule();
    }

    private void Fit()
    {
        _queued = false;
        if (_disposed || !IsEnabled) return;

        var appWindow = _window.AppWindow;
        if (!CanResize(appWindow))
        {
            _pending = true;
            return;
        }

        // The content change has to be laid out before it is measured (collapsed chart, notice line).
        _view.UpdateLayout();
        if (_view.MeasureContent() is not { } content)
        {
            _pending = true;
            ArmRetry();
            return;
        }
        _pending = false;

        Resize(appWindow, content, Math.Max(0, _titleBar.ActualHeight));
    }

    /// <summary>Applies <see cref="ContentFitCalculator"/> to <paramref name="content"/> (title bar excluded) and resizes.</summary>
    private void Resize(AppWindow appWindow, ContentFitInput content, double titleBar)
    {
        content = content with
        {
            FixedHeight = content.FixedHeight + titleBar,
            ExpandedMinimumClientHeight = content.ExpandedMinimumClientHeight + titleBar,
        };

        var current = CurrentRect(appWindow);
        int frameHeight = current.Height - appWindow.ClientSize.Height;
        double scale = _sizer.Scale;
        var (_, minimumHeight) = PlacementCalculator.MinimumSize(scale, _sizer.Spec);
        var workArea = ReadWorkArea(appWindow);

        var result = ContentFitCalculator.Compute(content, current, workArea, scale, frameHeight, minimumHeight);
        // A held minimum (modal dialog open) wins over a shorter fitted height.
        var target = DialogFitCalculator.EnsureClientHeight(result.Window, workArea, scale, frameHeight, _heldClientHeight);
        if (!ContentFitCalculator.IsSignificantChange(current, target)) return;

        appWindow.MoveAndResize(new RectInt32(target.X, target.Y, target.Width, target.Height));
    }

    /// <summary>
    /// The view could not be measured yet (body not laid out): try again once on its next layout pass, then wait for the
    /// next content change (no layout loop).
    /// </summary>
    private void ArmRetry()
    {
        if (!_retryAllowed || _retryArmed) return;
        _retryAllowed = false;
        _retryArmed = true;
        _view.LayoutUpdated += OnRetryLayoutUpdated;
    }

    private void OnRetryLayoutUpdated(object? sender, object e)
    {
        DisarmRetry();
        if (_pending) Schedule();
    }

    private void DisarmRetry()
    {
        if (!_retryArmed) return;
        _retryArmed = false;
        _view.LayoutUpdated -= OnRetryLayoutUpdated;
    }

    /// <summary>False while hidden, maximized, minimized or snapped / arranged: the window keeps its size.</summary>
    private static bool CanResize(AppWindow appWindow) =>
        appWindow.IsVisible
        && appWindow.Presenter is not OverlappedPresenter { State: OverlappedPresenterState.Maximized or OverlappedPresenterState.Minimized }
        && !WindowArrangement.IsArranged((nint)Win32Interop.GetWindowFromWindowId(appWindow.Id));

    private static ScreenRect CurrentRect(AppWindow appWindow)
    {
        var position = appWindow.Position;
        var size = appWindow.Size;
        return new ScreenRect(position.X, position.Y, size.Width, size.Height);
    }

    /// <summary>Work area of the screen showing the window (empty when it can't be read: no bound).</summary>
    private static ScreenRect ReadWorkArea(AppWindow appWindow)
    {
        var display = DisplayArea.GetFromWindowId(appWindow.Id, DisplayAreaFallback.Nearest);
        if (display is null) return default;
        var area = display.WorkArea;
        return new ScreenRect(area.X, area.Y, area.Width, area.Height);
    }
}
