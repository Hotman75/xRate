using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using xRate.Presentation.Abstractions;

namespace xRate.App.Interop;

/// <summary>
/// Anchor of a popup opened without a tray icon click (Jump List task "Quick convert"): the mouse cursor (the user just
/// clicked the taskbar), otherwise the centre of the primary work area.
/// </summary>
internal static class CursorPosition
{
    /// <summary>Cursor position in physical pixels; centre of the primary work area when it cannot be read.</summary>
    public static ScreenPoint AnchorOrWorkAreaCenter()
    {
        if (GetCursorPos(out var point)) return new ScreenPoint(point.X, point.Y);
        try
        {
            var work = DisplayArea.Primary.WorkArea;
            return new ScreenPoint(work.X + (work.Width / 2), work.Y + (work.Height / 2));
        }
        catch (System.Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"CursorPosition: primary display unavailable: {ex.Message}");
            return new ScreenPoint(0, 0);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out POINT lpPoint);
}
