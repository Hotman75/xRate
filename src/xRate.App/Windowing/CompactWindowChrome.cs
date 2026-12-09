using System;
using System.Runtime.InteropServices;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;
using xRate.Core.Settings;
using xRate.Presentation.Windowing;

namespace xRate.App.Windowing;

/// <summary>
/// Frame of the compact window: borderless
/// <see cref="OverlappedPresenter"/> (resizable from its borders, no maximize/minimize, Windows 11 rounded corners and
/// shadow kept), hidden from Alt+Tab and the taskbar, client size at the window DPI: width <see cref="ContentWidth"/>
/// (<see cref="WindowSizeSpec.Compact"/> by default), height <see cref="ContentHeight"/> (follows the number of rows,
/// <see cref="SetContentHeight"/>, until the user resizes the window: <see cref="IsUserSized"/>), and the drag area
/// (<see cref="NonClientRegionKind.Caption"/>) recomputed on size and DPI changes.
/// Pitfalls: SetBorderAndTitleBar AFTER SetPresenter; NO ExtendsContentIntoTitleBar (it brings
/// back a ~31 px caption); the XAML content also covers the former caption, so the size is corrected after the first layout.
/// UI thread only.
/// </summary>
public sealed class CompactWindowChrome : IDisposable
{
    private readonly Window _window;
    private readonly OverlappedPresenter _presenter;
    private readonly WindowSizeSpec _spec;
    private FrameworkElement? _root;
    private FrameworkElement? _dragArea;
    private XamlRoot? _xamlRoot;
    private double _lastScale;
    private int _contentWidth;
    private int _contentHeight;
    // True while this class resizes the window itself: such size changes are not the user's.
    private bool _resizing;
    // Outer window size minus XAML content size, physical pixels (borders, missing caption); measured on the content's
    // SizeChanged (layout consistent with the window size), reset on DPI change. Null until known.
    private (int Width, int Height)? _frame;
    private bool _disposed;

    public CompactWindowChrome(Window window, WindowSizeSpec spec)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
        _spec = spec ?? throw new ArgumentNullException(nameof(spec));
        _contentWidth = spec.DefaultWidth;
        _contentHeight = spec.DefaultHeight;

        _presenter = OverlappedPresenter.Create();
        _presenter.IsResizable = true;
        _presenter.IsMaximizable = false;
        _presenter.IsMinimizable = false;
        window.AppWindow.SetPresenter(_presenter);
        // AFTER SetPresenter (ignored before). hasBorder keeps the rounded corners and the shadow.
        _presenter.SetBorderAndTitleBar(hasBorder: true, hasTitleBar: false);
        window.AppWindow.IsShownInSwitchers = false;
        window.AppWindow.Changed += OnAppWindowChanged;
    }

    /// <summary>Outer window size minus XAML content size (physical pixels), once measured; null before.</summary>
    public (int Width, int Height)? Frame => _frame;

    /// <summary>Raised when <see cref="Frame"/> changed (first layout, DPI change).</summary>
    public event EventHandler? FrameChanged;

    /// <summary>True once the user resized the window (or a saved size was applied): the rows no longer drive the height.</summary>
    public bool IsUserSized { get; private set; }

    /// <summary>Wanted width of the XAML content, logical pixels (<see cref="WindowSizeSpec.DefaultWidth"/> at first).</summary>
    public int ContentWidth => _contentWidth;

    /// <summary>Window kept above the others.</summary>
    public bool IsAlwaysOnTop
    {
        get => _presenter.IsAlwaysOnTop;
        set => _presenter.IsAlwaysOnTop = value;
    }

    /// <summary>Current scale of the window (DPI / 96), from the XAML root once loaded.</summary>
    public double Scale
    {
        get
        {
            double scale = _xamlRoot?.RasterizationScale ?? 0;
            return scale > 0 ? scale : 1.0;
        }
    }

    /// <summary>Wanted height of the XAML content, logical pixels (<see cref="WindowSizeSpec.DefaultHeight"/> at first).</summary>
    public int ContentHeight => _contentHeight;

    /// <summary>
    /// Client size from <see cref="ContentWidth"/> and <see cref="ContentHeight"/> at the
    /// current DPI of the window (usable before the content is loaded; corrected after the first layout).
    /// </summary>
    public void ResizeClient()
    {
        uint dpi = GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(_window));
        double scale = dpi == 0 ? 1.0 : dpi / 96.0;
        _resizing = true;
        try
        {
            _window.AppWindow.ResizeClient(new SizeInt32(
                (int)Math.Ceiling(_contentWidth * scale),
                (int)Math.Ceiling(_contentHeight * scale)));
        }
        finally
        {
            _resizing = false;
        }
    }

    /// <summary>
    /// Size chosen earlier by the user (logical pixels, kept within the spec minimum): applied now, and the rows no
    /// longer drive the height (<see cref="IsUserSized"/>).
    /// </summary>
    public void SetUserSize(int logicalWidth, int logicalHeight)
    {
        if (_disposed) return;
        IsUserSized = true;
        _contentWidth = Math.Clamp(logicalWidth, _spec.MinWidth, CompactPreferences.MaxWidth);
        // Saved on a larger monitor: never taller than the current work area.
        _contentHeight = Math.Clamp(logicalHeight, _spec.MinHeight, Math.Max(_spec.MinHeight, WorkAreaLogicalHeight()));
        if (_root?.XamlRoot is not null && _root.ActualHeight > 0) FitContentSize();
        else ResizeClient();
    }

    /// <summary>
    /// Back to the automatic size: default width, height given by <paramref name="automaticHeight"/> (rows),
    /// and the rows drive the height again.
    /// </summary>
    public void ResetToAutomatic(int automaticHeight)
    {
        if (_disposed) return;
        IsUserSized = false;
        _contentWidth = _spec.DefaultWidth;
        _contentHeight = Math.Max(_spec.MinHeight, automaticHeight);
        if (_root?.XamlRoot is not null && _root.ActualHeight > 0) FitContentSize();
        else ResizeClient();
    }

    /// <summary>Height of the work area of the window's monitor, logical pixels (large value when unknown).</summary>
    private int WorkAreaLogicalHeight()
    {
        if (DisplayArea.GetFromWindowId(_window.AppWindow.Id, DisplayAreaFallback.Nearest) is not { } display) return int.MaxValue;
        uint dpi = GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(_window));
        double scale = dpi == 0 ? 1.0 : dpi / 96.0;
        return (int)Math.Floor(display.WorkArea.Height / scale);
    }

    /// <summary>
    /// New content height (logical pixels, at least <see cref="WindowSizeSpec.MinHeight"/>), e.g. when the number of
    /// Rows changes. The top-left corner is kept, unless the bottom would leave the work area: the window then
    /// moves up inside it. Ignored once the user has resized the window (<see cref="IsUserSized"/>).
    /// </summary>
    public void SetContentHeight(int logicalHeight)
    {
        int height = Math.Max(_spec.MinHeight, logicalHeight);
        if (_disposed || IsUserSized || height == _contentHeight) return;
        _contentHeight = height;
        if (_root?.XamlRoot is not null && _root.ActualHeight > 0) FitContentSize();
        else ResizeClient();
    }

    /// <summary>
    /// Follows <paramref name="root"/> (window content) and <paramref name="dragArea"/> (title bar minus its buttons):
    /// size correction and drag region on load, on size changes and on DPI changes.
    /// </summary>
    public void Attach(FrameworkElement root, FrameworkElement dragArea)
    {
        _root = root ?? throw new ArgumentNullException(nameof(root));
        _dragArea = dragArea ?? throw new ArgumentNullException(nameof(dragArea));
        _root.Loaded += OnRootLoaded;
        _root.SizeChanged += OnRootSizeChanged;
        _dragArea.SizeChanged += OnLayoutChanged;
        if (_root.IsLoaded) OnRootLoaded(_root, new RoutedEventArgs());
    }

    /// <summary>Recomputes the drag region now (e.g. after the buttons changed width).</summary>
    public void UpdateDragRegion()
    {
        if (_disposed || _root?.XamlRoot is null || _dragArea is null) return;
        double scale = _root.XamlRoot.RasterizationScale;
        var origin = _dragArea.TransformToVisual(null).TransformPoint(default);
        var rect = new RectInt32(
            (int)Math.Round(origin.X * scale),
            (int)Math.Round(origin.Y * scale),
            (int)Math.Round(_dragArea.ActualWidth * scale),
            (int)Math.Round(_dragArea.ActualHeight * scale));
        InputNonClientPointerSource.GetForWindowId(_window.AppWindow.Id).SetRegionRects(NonClientRegionKind.Caption, [rect]);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _window.AppWindow.Changed -= OnAppWindowChanged;
        if (_root is not null)
        {
            _root.Loaded -= OnRootLoaded;
            _root.SizeChanged -= OnRootSizeChanged;
        }
        if (_dragArea is not null) _dragArea.SizeChanged -= OnLayoutChanged;
        if (_xamlRoot is not null) _xamlRoot.Changed -= OnXamlRootChanged;
        _xamlRoot = null;
    }

    private void OnRootLoaded(object sender, RoutedEventArgs e)
    {
        if (_disposed || _root?.XamlRoot is not { } xamlRoot) return;
        if (!ReferenceEquals(_xamlRoot, xamlRoot))
        {
            if (_xamlRoot is not null) _xamlRoot.Changed -= OnXamlRootChanged;
            _xamlRoot = xamlRoot;
            _xamlRoot.Changed += OnXamlRootChanged;
        }
        _lastScale = xamlRoot.RasterizationScale;
        FitContentSize();
        UpdateDragRegion();
    }

    private void OnRootSizeChanged(object sender, SizeChangedEventArgs e)
    {
        MeasureFrame();
        UpdateDragRegion();
    }

    private void OnLayoutChanged(object sender, SizeChangedEventArgs e) => UpdateDragRegion();

    /// <summary>
    /// Size change not made by this class: the user dragged a border. The new content size (window size minus the
    /// measured frame, at the current DPI) becomes the wanted one, so later fits keep it.
    /// A DPI change resizes the window too (before the XAML root reports the new scale): ignored while the DPI of the
    /// window differs from the last known scale, then the refit of <see cref="OnXamlRootChanged"/> keeps the logical size.
    /// </summary>
    private void OnAppWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (_disposed || _resizing || !args.DidSizeChange || _frame is not { } frame || _root?.XamlRoot is null) return;
        uint dpi = GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(_window));
        double scale = dpi == 0 ? 1.0 : dpi / 96.0;
        if (_lastScale > 0 && Math.Abs(scale - _lastScale) >= 0.001) return;
        // Snapped by Windows (half or quarter of the screen): not a size chosen by the user, never saved.
        if (IsWindowArranged(WinRT.Interop.WindowNative.GetWindowHandle(_window))) return;
        var size = sender.Size;
        int width = Math.Clamp((int)Math.Round((size.Width - frame.Width) / scale), _spec.MinWidth, CompactPreferences.MaxWidth);
        int height = Math.Clamp((int)Math.Round((size.Height - frame.Height) / scale), _spec.MinHeight, CompactPreferences.MaxHeight);
        if (Math.Abs(width - _contentWidth) < 2 && Math.Abs(height - _contentHeight) < 2) return;
        _contentWidth = width;
        _contentHeight = height;
        IsUserSized = true;
    }

    private void OnXamlRootChanged(XamlRoot sender, XamlRootChangedEventArgs args)
    {
        if (_disposed) return;
        double scale = sender.RasterizationScale;
        if (Math.Abs(scale - _lastScale) < 0.001) return;
        _lastScale = scale;
        // New DPI (other monitor, scale changed): the frame changes too (measured again on the next SizeChanged);
        // logical size back to the wanted one, then the region in physical pixels.
        _frame = null;
        FrameChanged?.Invoke(this, EventArgs.Empty);
        FitContentSize();
        UpdateDragRegion();
    }

    /// <summary>Non-client overhead from the window size and the content size just laid out.</summary>
    private void MeasureFrame()
    {
        if (_disposed || _root?.XamlRoot is null || _root.ActualWidth <= 0 || _root.ActualHeight <= 0) return;
        double scale = _root.XamlRoot.RasterizationScale;
        if (Math.Abs(scale - _lastScale) >= 0.001 && _lastScale > 0) return; // DPI change pending: OnXamlRootChanged decides
        var size = _window.AppWindow.Size;
        (int Width, int Height) frame = (
            size.Width - (int)Math.Round(_root.ActualWidth * scale),
            size.Height - (int)Math.Round(_root.ActualHeight * scale));
        if (_frame == frame) return;
        _frame = frame;
        FrameChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Without a title bar, the XAML also covers the former caption (~31 px) that ResizeClient does not count:
    /// the window is sized so that the XAML gets the wanted size (top-left corner kept, then kept inside the work area).
    /// With a known frame the outer size is computed directly (repeated calls before the next layout do not add up);
    /// otherwise it is corrected from the XAML size actually obtained.
    /// </summary>
    private void FitContentSize()
    {
        if (_root?.XamlRoot is null || _root.ActualWidth <= 0 || _root.ActualHeight <= 0) return;
        double scale = _root.XamlRoot.RasterizationScale;
        var size = _window.AppWindow.Size;
        SizeInt32 target;
        if (_frame is { } frame)
        {
            target = new SizeInt32(
                (int)Math.Round(_contentWidth * scale, MidpointRounding.AwayFromZero) + frame.Width,
                (int)Math.Round(_contentHeight * scale, MidpointRounding.AwayFromZero) + frame.Height);
            // One physical pixel of tolerance: rounding of the layout, no resize loop.
            if (Math.Abs(target.Width - size.Width) <= 1 && Math.Abs(target.Height - size.Height) <= 1) return;
        }
        else
        {
            double dw = _contentWidth - _root.ActualWidth;
            double dh = _contentHeight - _root.ActualHeight;
            if (Math.Abs(dw) < 0.5 && Math.Abs(dh) < 0.5) return;
            target = new SizeInt32(
                size.Width + (int)Math.Round(dw * scale),
                size.Height + (int)Math.Round(dh * scale));
        }
        _resizing = true;
        try
        {
            _window.AppWindow.Resize(target);
            KeepInsideWorkArea();
        }
        finally
        {
            _resizing = false;
        }
    }

    /// <summary>Moves the window up when its bottom left the work area of its monitor (after growing).</summary>
    private void KeepInsideWorkArea()
    {
        var appWindow = _window.AppWindow;
        if (DisplayArea.GetFromWindowId(appWindow.Id, DisplayAreaFallback.Nearest) is not { } display) return;
        var wa = display.WorkArea;
        var pos = appWindow.Position;
        int top = CompactLayout.KeepBottomInside(pos.Y, appWindow.Size.Height, new ScreenRect(wa.X, wa.Y, wa.Width, wa.Height));
        if (top != pos.Y) appWindow.Move(new PointInt32(pos.X, top));
    }

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowArranged(IntPtr hwnd);
}
