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
/// Taille minimale (WM_GETMINMAXINFO, recalculée au ppp courant de la fenêtre) et placement initial
/// (placement enregistré restauré ou taille par défaut centrée) d'UNE fenêtre.
/// Remplace WindowHelper.SetupWindow (branchement en T9) ; contrairement à lui, l'état est par instance.
/// Choix : sous-classement de la procédure de fenêtre plutôt qu'OverlappedPresenter.PreferredMinimumWidth/Height
/// (unités et comportement au changement de ppp non confirmés, voir docs/v2/PHASE2.md, Risques).
/// Thread UI uniquement.
/// </summary>
public sealed class WindowSizer : IDisposable
{
    private const int GWLP_WNDPROC = -4;
    private const uint WM_GETMINMAXINFO = 0x0024;
    private const uint WM_NCDESTROY = 0x0082;

    // Garde les instances en vie tant que leur procédure est installée : le délégué natif ne doit pas être collecté
    // même si l'appelant ne conserve pas de référence.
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

    /// <summary>Tailles par défaut et minimales (pixels logiques).</summary>
    public WindowSizeSpec Spec { get; }

    /// <summary>Facteur d'échelle courant de la fenêtre (ppp / 96).</summary>
    public double Scale
    {
        get
        {
            uint dpi = GetDpiForWindow(_hwnd);
            return dpi == 0 ? 1.0 : dpi / 96.0;
        }
    }

    /// <summary>
    /// Place la fenêtre : <paramref name="saved"/> s'il touche encore un écran, sinon taille par
    /// défaut centrée sur l'écran principal. Ne restaure jamais d'état maximisé.
    /// </summary>
    public void ApplyInitialPlacement(WindowPlacement? saved)
    {
        var (workAreas, primary) = ReadWorkAreas();
        var rect = PlacementCalculator.Compute(saved, workAreas, primary, Scale, Spec);
        _window.AppWindow.MoveAndResize(new RectInt32(rect.X, rect.Y, rect.Width, rect.Height));
    }

    /// <summary>
    /// Retire la taille minimale. Sans effet si une autre procédure a été installée par-dessus
    /// (la chaîne serait cassée) : la nôtre reste alors active jusqu'à la destruction de la fenêtre.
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
        // Accès par index : l'énumération de cette collection a posé problème avec CsWinRT.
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
            var (minWidth, minHeight) = PlacementCalculator.MinimumSize(Scale, Spec);
            var mmi = Marshal.PtrToStructure<MINMAXINFO>(lParam);
            mmi.ptMinTrackSize.x = minWidth;
            mmi.ptMinTrackSize.y = minHeight;
            Marshal.StructureToPtr(mmi, lParam, false);
        }

        var result = CallWindowProc(_previousWndProc, hWnd, msg, wParam, lParam);

        // Dernier message de la fenêtre : on se désinstalle et on libère l'instance.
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
