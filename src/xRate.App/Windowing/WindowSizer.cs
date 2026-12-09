using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;
using xRate.Core.Settings;
using xRate.Presentation.Windowing;

namespace xRate.App.Windowing;

/// <summary>
/// Minimum size (WM_GETMINMAXINFO, recomputed at the window's current DPI) and initial placement
/// (saved placement restored or centered default size) of ONE window.
/// Replaces WindowHelper.SetupWindow; unlike it, the state is per instance.
/// Choice: subclassing the window procedure rather than OverlappedPresenter.PreferredMinimumWidth/Height
/// (units and behavior on DPI change not confirmed).
/// UI thread only.
/// </summary>
public sealed class WindowSizer : IDisposable
{
    private const int GWLP_WNDPROC = -4;
    private const uint WM_GETMINMAXINFO = 0x0024;
    private const uint WM_NCDESTROY = 0x0082;
    private const uint WM_NCLBUTTONDBLCLK = 0x00A3;
    private const int HTCAPTION = 2;

    // Keeps instances alive as long as their procedure is installed: the native delegate must not be collected
    // even if the caller keeps no reference.
    private static readonly HashSet<WindowSizer> s_alive = [];

    private readonly Window _window;
    private readonly IntPtr _hwnd;
    private readonly WndProcDelegate _wndProc;
    private readonly IntPtr _wndProcPointer;
    private IntPtr _previousWndProc;

    public WindowSizer(Window window, WindowSizeSpec spec)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
        Spec = spec ?? throw new ArgumentNullException(nameof(spec));
        _hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);

        _wndProc = WindowProc;
        _wndProcPointer = Marshal.GetFunctionPointerForDelegate(_wndProc);
        _previousWndProc = SetWindowLongPtr(_hwnd, GWLP_WNDPROC, _wndProcPointer);
        s_alive.Add(this);
    }

    /// <summary>Default and minimum sizes (logical pixels).</summary>
    public WindowSizeSpec Spec { get; }

    /// <summary>
    /// Minimum height (logical pixels) set by the content fit when the content is shorter than
    /// <see cref="WindowSizeSpec.MinHeight"/> (<see cref="ContentFitCalculator.ContentMinimum"/>); null: the spec minimum.
    /// </summary>
    public double? ContentMinimumHeight { get; set; }

    /// <summary>
    /// Physical pixels added to the minimum size: frame around a content that covers the whole window (compact window,
    /// whose spec gives the content size). Zero by default.
    /// </summary>
    public (int Width, int Height) MinimumFrame { get; set; }

    /// <summary>
    /// Largest content size while the user drags a border, logical pixels (<see cref="MinimumFrame"/> added);
    /// null: no maximum.
    /// </summary>
    public (int Width, int Height)? MaximumContent { get; set; }

    /// <summary>
    /// Double-click on the drag area (caption). With a subscriber, the click is consumed (no system maximize/restore).
    /// </summary>
    public event EventHandler? CaptionDoubleClicked;

    /// <summary>Current scale factor of the window (DPI / 96).</summary>
    public double Scale
    {
        get
        {
            uint dpi = GetDpiForWindow(_hwnd);
            return dpi == 0 ? 1.0 : dpi / 96.0;
        }
    }

    /// <summary>
    /// Places the window: <paramref name="saved"/> if it still touches a screen, otherwise default size
    /// centered on the primary screen. Never restores a maximized state.
    /// </summary>
    public void ApplyInitialPlacement(WindowPlacement? saved)
    {
        var (workAreas, primary) = ReadWorkAreas();
        var rect = PlacementCalculator.Compute(saved, workAreas, primary, Scale, Spec);
        _window.AppWindow.MoveAndResize(new RectInt32(rect.X, rect.Y, rect.Width, rect.Height));
    }

    /// <summary>
    /// Removes the minimum size. No effect if another procedure was installed on top
    /// (the chain would break): ours then stays active until the window is destroyed.
    /// </summary>
    public void Dispose()
    {
        if (_previousWndProc == IntPtr.Zero) return;
        if (GetWindowLongPtr(_hwnd, GWLP_WNDPROC) != _wndProcPointer) return;
        Uninstall();
    }

    private void Uninstall()
    {
        SetWindowLongPtr(_hwnd, GWLP_WNDPROC, _previousWndProc);
        _previousWndProc = IntPtr.Zero;
        s_alive.Remove(this);
    }

    private static (IReadOnlyList<ScreenRect> WorkAreas, ScreenRect Primary) ReadWorkAreas()
    {
        var list = new List<ScreenRect>();
        var all = DisplayArea.FindAll();
        // Access by index: enumerating this collection caused problems with CsWinRT.
        for (int i = 0; i < all.Count; i++)
            list.Add(ToScreenRect(all[i].WorkArea));

        var primary = DisplayArea.Primary is { } p ? ToScreenRect(p.WorkArea) : (list.Count > 0 ? list[0] : default);
        return (list, primary);
    }

    private static ScreenRect ToScreenRect(RectInt32 r) => new(r.X, r.Y, r.Width, r.Height);

    private IntPtr WindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == WM_GETMINMAXINFO && lParam != IntPtr.Zero)
        {
            double scale = Scale;
            var (minWidth, minHeight) = PlacementCalculator.MinimumSize(scale, Spec);
            if (ContentMinimumHeight is { } content)
                minHeight = ContentFitCalculator.ContentMinimum(minHeight, (int)Math.Ceiling(content * scale - 0.001));
            var mmi = Marshal.PtrToStructure<MINMAXINFO>(lParam);
            mmi.ptMinTrackSize.x = minWidth + Math.Max(0, MinimumFrame.Width);
            mmi.ptMinTrackSize.y = minHeight + Math.Max(0, MinimumFrame.Height);
            if (MaximumContent is { } max)
            {
                mmi.ptMaxTrackSize.x = Math.Max(mmi.ptMinTrackSize.x, (int)Math.Floor(max.Width * scale) + Math.Max(0, MinimumFrame.Width));
                mmi.ptMaxTrackSize.y = Math.Max(mmi.ptMinTrackSize.y, (int)Math.Floor(max.Height * scale) + Math.Max(0, MinimumFrame.Height));
            }
            Marshal.StructureToPtr(mmi, lParam, false);
        }

        if (msg == WM_NCLBUTTONDBLCLK && wParam == HTCAPTION && CaptionDoubleClicked is { } doubleClicked)
        {
            doubleClicked(this, EventArgs.Empty);
            return IntPtr.Zero;
        }

        var result = CallWindowProc(_previousWndProc, hWnd, msg, wParam, lParam);

        // Last message of the window: uninstall ourselves and release the instance.
        if (msg == WM_NCDESTROY && _previousWndProc != IntPtr.Zero) Uninstall();

        return result;
    }

    private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int x; public int y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MINMAXINFO
    {
        public POINT ptReserved;
        public POINT ptMaxSize;
        public POINT ptMaxPosition;
        public POINT ptMinTrackSize;
        public POINT ptMaxTrackSize;
    }

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll", EntryPoint = "CallWindowProcW")]
    private static extern IntPtr CallWindowProc(IntPtr lpPrevWndFunc, IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
}
