using System;
using System.Runtime.InteropServices;

namespace xRate.App.Interop;

/// <summary>
/// RETOURS-TESTS §7 R1: snapped / arranged window (Snap layouts, Aero Snap), through user32 <c>IsWindowArranged</c>.
/// The export is missing on older Windows 10 builds: treated as "not arranged" (checked once).
/// </summary>
internal static class WindowArrangement
{
    private static bool s_unavailable;

    /// <summary>True when <paramref name="hwnd"/> is snapped / arranged by Windows; false when unknown.</summary>
    public static bool IsArranged(nint hwnd)
    {
        if (hwnd == 0 || s_unavailable) return false;
        try
        {
            return IsWindowArranged(hwnd);
        }
        catch (EntryPointNotFoundException)
        {
            s_unavailable = true;
            return false;
        }
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowArranged(IntPtr hWnd);
}
