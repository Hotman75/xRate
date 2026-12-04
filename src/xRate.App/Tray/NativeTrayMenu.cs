using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using xRate.App.Interop;
using xRate.Presentation.Abstractions;

namespace xRate.App.Tray;

/// <summary>
/// <see cref="ITrayMenuPresenter"/> through a Win32 context menu (TrackPopupMenuEx, modal, TPM_RETURNCMD).
/// The choice is reported by <see cref="ItemInvoked"/> (item Id) after the menu closes;
/// nothing is raised if the menu closes without a choice. Ids must be non-zero (0 = cancel).
/// UI thread only.
/// </summary>
public sealed class NativeTrayMenu : ITrayMenuPresenter
{
    private const uint MF_STRING = 0x0000;
    private const uint MF_GRAYED = 0x0001;
    private const uint MF_SEPARATOR = 0x0800;

    private const uint TPM_LEFTALIGN = 0x0000;
    private const uint TPM_RIGHTALIGN = 0x0008;
    private const uint TPM_BOTTOMALIGN = 0x0020;
    private const uint TPM_RIGHTBUTTON = 0x0002;
    private const uint TPM_NONOTIFY = 0x0080;
    private const uint TPM_RETURNCMD = 0x0100;

    private const int SM_MENUDROPALIGNMENT = 40;
    private const uint WM_NULL = 0x0000;

    private readonly HiddenWindow _window;

    public NativeTrayMenu(HiddenWindow window)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
    }

    /// <summary>Id of the chosen item (raised after the menu closes, on the UI thread).</summary>
    public event EventHandler<int>? ItemInvoked;

    public void Show(IReadOnlyList<TrayMenuItem> items, ScreenPoint at)
    {
        ArgumentNullException.ThrowIfNull(items);
        nint hwnd = _window.Handle;
        if (hwnd == 0 || items.Count == 0) return;

        nint menu = CreatePopupMenu();
        if (menu == 0) return;

        int command;
        try
        {
            foreach (var item in items)
            {
                if (item.IsSeparator)
                    AppendMenuW(menu, MF_SEPARATOR, 0, null);
                else if (item.Id != 0)
                    AppendMenuW(menu, MF_STRING | (item.IsEnabled ? 0 : MF_GRAYED), (nuint)(uint)item.Id, item.Text);
            }

            uint align = GetSystemMetrics(SM_MENUDROPALIGNMENT) != 0 ? TPM_RIGHTALIGN : TPM_LEFTALIGN;

            // Without a foreground window, the menu does not close when clicking elsewhere (KB135788).
            SetForegroundWindow(hwnd);
            command = TrackPopupMenuEx(menu, align | TPM_BOTTOMALIGN | TPM_RIGHTBUTTON | TPM_RETURNCMD | TPM_NONOTIFY,
                at.X, at.Y, hwnd, 0);
            // Forces a task switch so the next display works (same article).
            PostMessageW(hwnd, WM_NULL, 0, 0);
        }
        finally
        {
            DestroyMenu(menu);
        }

        if (command != 0) ItemInvoked?.Invoke(this, command);
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AppendMenuW(nint hMenu, uint uFlags, nuint uIDNewItem, string? lpNewItem);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int TrackPopupMenuEx(nint hMenu, uint uFlags, int x, int y, nint hwnd, nint lptpm);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyMenu(nint hMenu);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(nint hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessageW(nint hWnd, uint msg, nint wParam, nint lParam);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);
}
