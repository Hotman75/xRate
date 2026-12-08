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
/// that tall until <see cref="ReleaseMinimumClientHeight"/>, then the window is fitted to its content again, from the top
/// edge it had before the hold grew it (unless the user moved it meanwhile, see
/// <see cref="DialogFitCalculator.RestoreAfterHold"/>).
/// UI thread only.
/// </summary>
public sealed class ContentHeightFitter : IDisposable
{
    private readonly Window _window;
    private readonly MainView _view;
    private readonly FrameworkElement _titleBar;
    private readonly WindowSizer _sizer;
    private bool _enabled = true;
    private bool _queued;
    private bool _pending;
    private bool _disposed;
    private bool _retryAllowed = true;
    private bool _retryArmed;
    private double _heldClientHeight;

    // Hold tracking (see ReleaseMinimumClientHeight): window before the first grow of the hold (empty: not grown), last
    // rectangle applied while holding, and whether the user moved the window between two of them.
    private ScreenRect _beforeHold;
    private ScreenRect _lastHoldApplied;
    private bool _movedDuringHold;

    // Set on release when the window has to go back to its top edge before the hold: consumed by the next fit.
    private bool _restorePending;
    private ScreenRect _restoreBeforeHold;
    private ScreenRect _restoreLastApplied;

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
    public bool IsEnabled
    {
        get => _enabled;
        set
        {
            _enabled = value;
            // Fixed size: the spec minimum applies again, not one left by an earlier fit or estimate.
            if (!value) _sizer.ContentMinimumHeight = null;
        }
    }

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
        if (_heldClientHeight <= 0) StartHoldTracking();
        _heldClientHeight = clientHeight;
        // While a dialog holds the window, manual resizing keeps the spec minimum (the dialog would be cut further).
        _sizer.ContentMinimumHeight = null;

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
            Apply(appWindow, current, target);
    }

    /// <summary>
    /// Ends <see cref="HoldMinimumClientHeight"/>: the window is fitted to its content again. When the hold grew the
    /// window and the user did not move it meanwhile, the fit starts from the top edge the window had before the hold
    /// (it goes back where it was, see <see cref="DialogFitCalculator.RestoreAfterHold"/>); otherwise from where it is.
    /// </summary>
    public void ReleaseMinimumClientHeight()
    {
        if (_heldClientHeight <= 0) return;
        _heldClientHeight = 0;

        _restorePending = !_beforeHold.IsEmpty && !_movedDuringHold;
        _restoreBeforeHold = _beforeHold;
        _restoreLastApplied = _lastHoldApplied;
        ResetHoldTracking();
        Schedule();
    }

    /// <summary>A new hold starts: no grow recorded yet, and a restore left by a previous hold is dropped.</summary>
    private void StartHoldTracking()
    {
        _restorePending = false;
        ResetHoldTracking();
    }

    private void ResetHoldTracking()
    {
        _beforeHold = default;
        _lastHoldApplied = default;
        _movedDuringHold = false;
    }

    /// <summary>
    /// Moves and resizes the window to <paramref name="target"/>. While a minimum height is held, records the window
    /// before the first change (<see cref="ReleaseMinimumClientHeight"/> goes back to it) and notices a move by the user
    /// between two changes (then the user's position is kept on release).
    /// </summary>
    private void Apply(AppWindow appWindow, ScreenRect current, ScreenRect target)
    {
        bool holding = _heldClientHeight > 0;
        if (holding)
        {
            if (_beforeHold.IsEmpty) _beforeHold = current;
            else if (DialogFitCalculator.WasMoved(_lastHoldApplied, current)) _movedDuringHold = true;
        }

        appWindow.MoveAndResize(new RectInt32(target.X, target.Y, target.Width, target.Height));

        // The rectangle actually applied (the system may adjust it), compared on release to detect a move by the user.
        if (holding) _lastHoldApplied = CurrentRect(appWindow);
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

        // First fit after a released hold: start from the top edge the window had before the hold grew it (kept as is
        // when the user moved it meanwhile), in the same single move as the fit.
        var start = current;
        if (_restorePending)
        {
            _restorePending = false;
            start = DialogFitCalculator.RestoreAfterHold(_restoreBeforeHold, _restoreLastApplied, current);
        }

        // The spec minimum only pads a window when the content is taller than it: a short content (one currency) gets
        // a window just as tall, and manual resizing stops there (WindowSizer.ContentMinimumHeight).
        var fitted = ContentFitCalculator.Compute(content, start, workArea, scale, frameHeight, minimumHeight: 0);
        bool holding = _heldClientHeight > 0;
        int contentMinimum = holding ? minimumHeight : ContentFitCalculator.ContentMinimum(minimumHeight, fitted.Window.Height);
        _sizer.ContentMinimumHeight = holding ? null : contentMinimum / scale;
        var result = ContentFitCalculator.Compute(content, start, workArea, scale, frameHeight, contentMinimum);
        // A held minimum (modal dialog open) wins over a shorter fitted height.
        var target = DialogFitCalculator.EnsureClientHeight(result.Window, workArea, scale, frameHeight, _heldClientHeight);
        if (!ContentFitCalculator.IsSignificantChange(current, target)) return;

        Apply(appWindow, current, target);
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
