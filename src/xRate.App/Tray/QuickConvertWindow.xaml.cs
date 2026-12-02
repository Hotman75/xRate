using System;
using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;
using Windows.Graphics;
using Windows.System;
using xRate.App.Interop;
using xRate.App.Windowing;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Windowing;

namespace xRate.App.Tray;

/// <summary>
/// "Quick convert" window of the tray icon (phase 7b §2.4, T18), shell only: <see cref="LogicalWidth"/> logical
/// pixels wide at the DPI of the monitor of the anchor, height from the content (or <see cref="LogicalHeight"/>),
/// borderless <see cref="OverlappedPresenter"/> without title bar (rounded corners and shadow kept, as the compact
/// window), acrylic (<see cref="AlwaysActiveAcrylicBackdrop"/>, solid background when unsupported), always on top,
/// hidden from Alt+Tab. <see cref="Show"/> places it with <see cref="Placement"/> (TrayPopupPlacement of Lot B,
/// injected by the integration; a simple fallback otherwise) and activates it; it hides itself when it loses the
/// activation, on Escape and on a system close (Alt+F4). Only <see cref="CloseForExit"/> really closes it.
/// Content: <see cref="PopupContent"/> (QuickConvertView). UI thread only.
/// </summary>
public sealed partial class QuickConvertWindow : Window, ITrayPopup
{
    /// <summary>Width of the window in logical pixels (phase 7b §2.4).</summary>
    public const double LogicalWidth = 300;

    /// <summary>Height used when the content cannot be measured (logical pixels).</summary>
    public const double DefaultLogicalHeight = 168;

    // Gap between the anchor (tray icon) and the window in the fallback placement, logical pixels.
    private const double FallbackGap = 12;

    // Size corrections in a row after a layout (frame thickness learnt); more would mean a loop.
    private const int MaxFitPasses = 2;

    private readonly OverlappedPresenter _presenter;
    private XamlRoot? _xamlRoot;
    private ScreenPoint _anchor;
    private bool _hasAnchor;
    private double _scale = 1.0;
    private double _targetHeight = DefaultLogicalHeight;
    private SizeInt32 _frameExtra;
    private int _fitPasses;
    private bool _isShown;
    private bool _allowClose;
    private bool _isClosed;

    /// <summary>
    /// Top-left corner (physical pixels) of a window of <paramref name="width"/>×<paramref name="height"/> physical
    /// pixels anchored to <paramref name="anchor"/> inside <paramref name="workArea"/> (work area of its monitor).
    /// </summary>
    public delegate ScreenPoint PlacementFunc(ScreenPoint anchor, int width, int height, ScreenRect workArea);

    public QuickConvertWindow()
    {
        InitializeComponent();

        _presenter = OverlappedPresenter.Create();
        _presenter.IsResizable = false;
        _presenter.IsMaximizable = false;
        _presenter.IsMinimizable = false;
        AppWindow.SetPresenter(_presenter);
        // AFTER SetPresenter (ignored before). hasBorder keeps the Windows 11 rounded corners and the shadow.
        _presenter.SetBorderAndTitleBar(hasBorder: true, hasTitleBar: false);
        _presenter.IsAlwaysOnTop = true;
        AppWindow.IsShownInSwitchers = false;

        if (AlwaysActiveAcrylicBackdrop.IsSupported)
            SystemBackdrop = new AlwaysActiveAcrylicBackdrop();
        else
            FallbackBackground.Visibility = Visibility.Visible;

        WindowRoot.Loaded += OnRootLoaded;
        WindowRoot.SizeChanged += OnRootSizeChanged;
        WindowRoot.PreviewKeyDown += OnRootPreviewKeyDown;
        Activated += OnActivated;
        AppWindow.Closing += OnAppWindowClosing;
        Closed += OnClosed;
    }

    /// <summary>Raised after the window was shown and activated (the host gives the focus to the input).</summary>
    public event EventHandler? Opened;

    /// <summary>Raised after the window was hidden (focus lost, Escape, Alt+F4 or <see cref="Hide"/>).</summary>
    public event EventHandler? Hidden;

    /// <summary>Placement of <see cref="Show"/>; null uses a simple fallback (centred on the anchor, above it if possible).</summary>
    public PlacementFunc? Placement { get; set; }

    /// <summary>Content of the window (QuickConvertView, set by the integration).</summary>
    public object? PopupContent
    {
        get => ContentHost.Content;
        set => ContentHost.Content = value;
    }

    /// <summary>Fixed height in logical pixels; NaN (default) measures the content.</summary>
    public double LogicalHeight { get; set; } = double.NaN;

    /// <summary>True while the window is shown.</summary>
    public bool IsShown => _isShown;

    /// <summary>True when the window is closed (after <see cref="CloseForExit"/>).</summary>
    public bool IsClosed => _isClosed;

    /// <summary>Shows the window anchored to <paramref name="anchor"/> (physical pixels) and activates it.</summary>
    public void Show(ScreenPoint anchor)
    {
        if (_isClosed) return;

        _anchor = anchor;
        _hasAnchor = true;
        _fitPasses = 0;
        PlaceAtAnchor();

        AppWindow.Show(activateWindow: true);
        Activate();
        ForegroundWindow.Bring(WinRT.Interop.WindowNative.GetWindowHandle(this));

        bool wasShown = _isShown;
        _isShown = true;
        if (!wasShown) Opened?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Hides the window (no-op when hidden).</summary>
    public void Hide()
    {
        if (!_isShown || _isClosed) return;
        _isShown = false;
        AppWindow.Hide();
        Hidden?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Measures the content again and re-places the window at the same anchor (content height changed).</summary>
    public void RefreshLayout()
    {
        if (_isClosed || !_hasAnchor) return;
        _fitPasses = 0;
        PlaceAtAnchor();
    }

    /// <summary>Really closes the window (application exit only).</summary>
    public void CloseForExit()
    {
        if (_isClosed) return;
        _allowClose = true;
        Close();
    }

    /// <summary>
    /// Size at the DPI of the anchor's monitor (plus the frame thickness learnt after a layout), then position from
    /// <see cref="Placement"/> in the work area of that monitor.
    /// </summary>
    private void PlaceAtAnchor()
    {
        var anchorPoint = new PointInt32(_anchor.X, _anchor.Y);
        var display = DisplayArea.GetFromPoint(anchorPoint, DisplayAreaFallback.Nearest);
        if (display is null) return;
        var wa = display.WorkArea;
        var workArea = new ScreenRect(wa.X, wa.Y, wa.Width, wa.Height);

        _scale = ScaleAt(anchorPoint);
        _targetHeight = double.IsNaN(LogicalHeight) || LogicalHeight <= 0 ? MeasureContentHeight() : LogicalHeight;

        int width = (int)Math.Ceiling(LogicalWidth * _scale) + _frameExtra.Width;
        int height = (int)Math.Ceiling(_targetHeight * _scale) + _frameExtra.Height;

        var place = Placement ?? FallbackPlacement;
        var corner = place(_anchor, width, height, workArea);
        AppWindow.MoveAndResize(new RectInt32(corner.X, corner.Y, width, height));
    }

    /// <summary>Desired height of the content at <see cref="LogicalWidth"/>; <see cref="DefaultLogicalHeight"/> when unknown.</summary>
    private double MeasureContentHeight()
    {
        if (ContentHost.Content is null) return DefaultLogicalHeight;
        ContentHost.Measure(new Size(LogicalWidth, double.PositiveInfinity));
        double height = ContentHost.DesiredSize.Height;
        return height >= 1 ? Math.Ceiling(height) : DefaultLogicalHeight;
    }

    /// <summary>Centred horizontally on the anchor, above it when there is room (taskbar at the bottom), else below; kept in the work area.</summary>
    private ScreenPoint FallbackPlacement(ScreenPoint anchor, int width, int height, ScreenRect workArea)
    {
        int gap = (int)Math.Round(FallbackGap * _scale);
        int x = anchor.X - width / 2;
        int y = anchor.Y - height - gap;
        if (y < workArea.Y) y = anchor.Y + gap;

        x = Math.Clamp(x, workArea.X + gap, Math.Max(workArea.X + gap, workArea.Right - width - gap));
        y = Math.Clamp(y, workArea.Y + gap, Math.Max(workArea.Y + gap, workArea.Bottom - height - gap));
        return new ScreenPoint(x, y);
    }

    private void OnRootLoaded(object sender, RoutedEventArgs e)
    {
        if (WindowRoot.XamlRoot is not { } xamlRoot || ReferenceEquals(_xamlRoot, xamlRoot)) return;
        if (_xamlRoot is not null) _xamlRoot.Changed -= OnXamlRootChanged;
        _xamlRoot = xamlRoot;
        _xamlRoot.Changed += OnXamlRootChanged;
    }

    /// <summary>
    /// Without a title bar the XAML area differs slightly from the window size (frame, former caption): the
    /// difference is learnt from the real layout and the window re-placed, at most <see cref="MaxFitPasses"/> times.
    /// </summary>
    private void OnRootSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!_isShown || !_hasAnchor || _isClosed || WindowRoot.XamlRoot is null) return;
        if (WindowRoot.ActualWidth <= 0 || WindowRoot.ActualHeight <= 0) return;

        double dw = LogicalWidth - WindowRoot.ActualWidth;
        double dh = _targetHeight - WindowRoot.ActualHeight;
        if (Math.Abs(dw) < 0.5 && Math.Abs(dh) < 0.5)
        {
            _fitPasses = 0;
            return;
        }
        if (_fitPasses >= MaxFitPasses) return;
        _fitPasses++;

        double scale = WindowRoot.XamlRoot.RasterizationScale;
        _frameExtra = new SizeInt32(
            _frameExtra.Width + (int)Math.Round(dw * scale),
            _frameExtra.Height + (int)Math.Round(dh * scale));
        PlaceAtAnchor();
    }

    private void OnXamlRootChanged(XamlRoot sender, XamlRootChangedEventArgs args)
    {
        // New DPI (scale changed while shown): logical size back to 300 px at the new scale.
        if (_isShown && Math.Abs(sender.RasterizationScale - _scale) > 0.001) RefreshLayout();
    }

    private void OnRootPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Escape) return;
        e.Handled = true;
        Hide();
    }

    private void OnActivated(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState == WindowActivationState.Deactivated) Hide();
    }

    private void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_allowClose) return;
        args.Cancel = true;
        Hide();
    }

    private void OnClosed(object sender, WindowEventArgs args)
    {
        _isClosed = true;
        _isShown = false;
        WindowRoot.Loaded -= OnRootLoaded;
        WindowRoot.SizeChanged -= OnRootSizeChanged;
        WindowRoot.PreviewKeyDown -= OnRootPreviewKeyDown;
        Activated -= OnActivated;
        AppWindow.Closing -= OnAppWindowClosing;
        Closed -= OnClosed;
        if (_xamlRoot is not null) _xamlRoot.Changed -= OnXamlRootChanged;
        _xamlRoot = null;
        ContentHost.Content = null;
    }

    /// <summary>Scale (effective DPI / 96) of the monitor containing <paramref name="point"/>; the window's otherwise.</summary>
    private double ScaleAt(PointInt32 point)
    {
        try
        {
            nint monitor = MonitorFromPoint(new POINT { x = point.X, y = point.Y }, MONITOR_DEFAULTTONEAREST);
            if (monitor != 0 && GetDpiForMonitor(monitor, MDT_EFFECTIVE_DPI, out uint dpiX, out _) == 0 && dpiX > 0)
                return dpiX / 96.0;
        }
        catch (DllNotFoundException)
        {
            // shcore.dll missing: fall back to the window DPI.
        }

        uint dpi = GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this));
        return dpi == 0 ? 1.0 : dpi / 96.0;
    }

    private const uint MONITOR_DEFAULTTONEAREST = 2;
    private const int MDT_EFFECTIVE_DPI = 0;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int x;
        public int y;
    }

    [DllImport("user32.dll")]
    private static extern nint MonitorFromPoint(POINT pt, uint dwFlags);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(nint hmonitor, int dpiType, out uint dpiX, out uint dpiY);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);
}
