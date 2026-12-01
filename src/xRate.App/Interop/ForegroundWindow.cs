using System;
using System.Runtime.InteropServices;

namespace xRate.App.Interop;

/// <summary>Brings a window to the foreground (restored if minimized), as App.HandleActivation did in v1.1.</summary>
internal static class ForegroundWindow
{
    private const int SW_RESTORE = 9;

    /// <summary>Restores <paramref name="hwnd"/> if it is minimized, then SetForegroundWindow.</summary>
    public static void Bring(nint hwnd)
    {
        if (hwnd == 0) return;
        if (IsIconic(hwnd)) ShowWindow(hwnd, SW_RESTORE);
        SetForegroundWindow(hwnd);
    }

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);
}
