using System;
using System.Runtime.InteropServices;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;
using xRate.Presentation.Windowing;

namespace xRate.App.Windowing;

/// <summary>
/// Frame of the compact window (prototype VisualProto/CompactWindow, test 4 "RÉUSSI"): borderless
/// <see cref="OverlappedPresenter"/> (not resizable by the user, no maximize/minimize, Windows 11 rounded corners and
/// shadow kept), hidden from Alt+Tab and the taskbar, client size at the window DPI: width
/// <see cref="WindowSizeSpec.Compact"/>, height <see cref="ContentHeight"/> (follows the number of rows, R5,
/// <see cref="SetContentHeight"/>), and the drag area (<see cref="NonClientRegionKind.Caption"/>) recomputed on size
/// and DPI changes.
/// Pitfalls kept from the prototype: SetBorderAndTitleBar AFTER SetPresenter; NO ExtendsContentIntoTitleBar (it brings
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
    private int _contentHeight;
    // Outer window size minus XAML content size, physical pixels (borders, missing caption); measured on the content's
    // SizeChanged (layout consistent with the window size), reset on DPI change. Null until known.
    private (int Width, int Height)? _frame;
    private bool _disposed;

    public CompactWindowChrome(Window window, WindowSizeSpec spec)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
        _spec = spec ?? throw new ArgumentNullException(nameof(spec));
        _contentHeight = spec.DefaultHeight;

        _presenter = OverlappedPresenter.Create();
        _presenter.IsResizable = false;
        _presenter.IsMaximizable = false;
        _presenter.IsMinimizable = false;
        window.AppWindow.SetPresenter(_presenter);
        // AFTER SetPresenter (ignored before). hasBorder keeps the rounded corners and the shadow.
        _presenter.SetBorderAndTitleBar(hasBorder: true, hasTitleBar: false);
        window.AppWindow.IsShownInSwitchers = false;
    }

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
    /// Client size from <see cref="WindowSizeSpec.DefaultWidth"/> and <see cref="ContentHeight"/> at the
    /// current DPI of the window (usable before the content is loaded; corrected after the first layout).
    /// </summary>
    public void ResizeClient()
    {
        uint dpi = GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(_window));
        double scale = dpi == 0 ? 1.0 : dpi / 96.0;
        _window.AppWindow.ResizeClient(new SizeInt32(
            (int)Math.Ceiling(_spec.DefaultWidth * scale),
            (int)Math.Ceiling(_contentHeight * scale)));
    }

    /// <summary>
    /// New content height (logical pixels, at least <see cref="WindowSizeSpec.MinHeight"/>), e.g. when the number of
    /// rows changes (R5). The top-left corner is kept, unless the bottom would leave the work area: the window then
    /// moves up inside it.
    /// </summary>
    public void SetContentHeight(int logicalHeight)
    {
        int height = Math.Max(_spec.MinHeight, logicalHeight);
        if (_disposed || height == _contentHeight) return;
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

    private void OnXamlRootChanged(XamlRoot sender, XamlRootChangedEventArgs args)
    {
        if (_disposed) return;
        double scale = sender.RasterizationScale;
        if (Math.Abs(scale - _lastScale) < 0.001) return;
        _lastScale = scale;
        // New DPI (other monitor, scale changed): the frame changes too (measured again on the next SizeChanged);
        // logical size back to the wanted one, then the region in physical pixels.
        _frame = null;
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
        _frame = (
            size.Width - (int)Math.Round(_root.ActualWidth * scale),
            size.Height - (int)Math.Round(_root.ActualHeight * scale));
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
                (int)Math.Round(_spec.DefaultWidth * scale) + frame.Width,
                (int)Math.Round(_contentHeight * scale) + frame.Height);
            // One physical pixel of tolerance: rounding of the layout, no resize loop.
            if (Math.Abs(target.Width - size.Width) <= 1 && Math.Abs(target.Height - size.Height) <= 1) return;
        }
        else
        {
            double dw = _spec.DefaultWidth - _root.ActualWidth;
            double dh = _contentHeight - _root.ActualHeight;
            if (Math.Abs(dw) < 0.5 && Math.Abs(dh) < 0.5) return;
            target = new SizeInt32(
                size.Width + (int)Math.Round(dw * scale),
                size.Height + (int)Math.Round(dh * scale));
        }
        _window.AppWindow.Resize(target);
        KeepInsideWorkArea();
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
}
