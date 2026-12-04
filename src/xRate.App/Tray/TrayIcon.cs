using System;
using System.Runtime.InteropServices;
using xRate.App.Interop;
using xRate.Presentation.Abstractions;

namespace xRate.App.Tray;

/// <summary>
/// <see cref="ITrayIcon"/> through Shell_NotifyIconW (NOTIFYICON_VERSION_4), identified by hWnd + uID (no GUID:
/// a GUID ties the icon to the executable path, fragile with MSIX). Messages received on the <see cref="HiddenWindow"/>,
/// hence on the UI thread. Re-added on "TaskbarCreated" (explorer restart) if it is visible.
/// The icon (HICON) does not belong to this class: see <see cref="TrayIconImage"/>.
/// UI thread only.
/// </summary>
public sealed class TrayIcon : ITrayIcon, IDisposable
{
    /// <summary>Icon callback message (WM_APP + 1).</summary>
    public const uint CallbackMessage = 0x8000 + 1;

    private const uint NIM_ADD = 0x0, NIM_MODIFY = 0x1, NIM_DELETE = 0x2, NIM_SETVERSION = 0x4;
    private const uint NIF_MESSAGE = 0x1, NIF_ICON = 0x2, NIF_TIP = 0x4, NIF_SHOWTIP = 0x80;
    private const uint NOTIFYICON_VERSION_4 = 4;

    private const uint NIN_SELECT = 0x0400;
    private const uint NIN_KEYSELECT = 0x0401;
    private const uint WM_CONTEXTMENU = 0x007B;

    private readonly HiddenWindow _window;
    private readonly uint _id;
    private readonly uint _taskbarCreatedMessage;
    private nint _icon;
    private string _toolTip = "xRate";
    private bool _visible;
    private bool _added;
    private bool _disposed;

    /// <param name="window">Hidden window that receives the icon messages.</param>
    /// <param name="iconHandle">Displayed HICON (not owned, to be released by the caller after <see cref="Dispose"/>).</param>
    /// <param name="id">Icon identifier for this window.</param>
    public TrayIcon(HiddenWindow window, nint iconHandle, uint id = 1)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
        _icon = iconHandle;
        _id = id;
        _taskbarCreatedMessage = RegisterWindowMessageW("TaskbarCreated");
        _window.MessageReceived += OnMessage;
    }

    public event EventHandler? Activated;

    public event EventHandler<ScreenPoint>? MenuRequested;

    /// <summary>
    /// Desired state. If the add fails (taskbar missing at startup), the icon will be added on the
    /// next "TaskbarCreated" broadcast.
    /// </summary>
    public bool IsVisible
    {
        get => _visible;
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_visible == value) return;
            _visible = value;
            if (value) Add();
            else Remove();
        }
    }

    /// <summary>True when the icon is really in the notification area (NIM_ADD succeeded, not removed since).</summary>
    public bool IsAdded => _added && !_disposed;

    public void SetToolTip(string text)
    {
        _toolTip = text ?? string.Empty;
        if (!_added) return;
        var data = NotifyIconData.Create(_window.Handle, _id);
        data.uFlags = NIF_TIP | NIF_SHOWTIP;
        NotifyIconData.Write(data.szTip, _toolTip);
        Shell_NotifyIconW(NIM_MODIFY, ref data);
    }

    /// <summary>Replaces the displayed icon (DPI or theme change). HICON not owned.</summary>
    public void SetIcon(nint iconHandle)
    {
        _icon = iconHandle;
        if (!_added) return;
        var data = NotifyIconData.Create(_window.Handle, _id);
        data.uFlags = NIF_ICON;
        data.hIcon = _icon;
        Shell_NotifyIconW(NIM_MODIFY, ref data);
    }

    /// <summary>Removes the icon (NIM_DELETE) and unsubscribes from the window. Call before releasing the window.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        Remove();
        _visible = false;
        _window.MessageReceived -= OnMessage;
        Activated = null;
        MenuRequested = null;
        _disposed = true;
    }

    private void Add()
    {
        if (_window.Handle == 0) return;

        var data = NotifyIconData.Create(_window.Handle, _id);
        data.uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP | NIF_SHOWTIP;
        data.uCallbackMessage = CallbackMessage;
        data.hIcon = _icon;
        NotifyIconData.Write(data.szTip, _toolTip);

        _added = Shell_NotifyIconW(NIM_ADD, ref data);
        if (!_added) return;

        data.uTimeoutOrVersion = NOTIFYICON_VERSION_4;
        Shell_NotifyIconW(NIM_SETVERSION, ref data);
    }

    private void Remove()
    {
        if (!_added) return;
        var data = NotifyIconData.Create(_window.Handle, _id);
        Shell_NotifyIconW(NIM_DELETE, ref data);
        _added = false;
    }

    private void OnMessage(object? sender, HiddenWindowMessageEventArgs e)
    {
        if (e.Message == _taskbarCreatedMessage && _taskbarCreatedMessage != 0)
        {
            // Explorer restarted: the old icon disappeared with it.
            _added = false;
            if (_visible) Add();
            return; // broadcast message: let DefWindowProc handle it
        }

        if (e.Message != CallbackMessage) return;

        // Version 4: LOWORD(lParam) = event, HIWORD(lParam) = uID, wParam = anchor point (x, y) on screen.
        uint notification = (uint)(e.LParam & 0xFFFF);
        uint iconId = (uint)((e.LParam >> 16) & 0xFFFF);
        if (iconId != _id) return;

        e.Handled = true;
        switch (notification)
        {
            // A left click sends WM_LBUTTONDOWN, WM_LBUTTONUP then NIN_SELECT: we only react to NIN_SELECT
            // so as not to raise Activated twice. NIN_KEYSELECT = Space / Enter on the keyboard.
            case NIN_SELECT:
            case NIN_KEYSELECT:
                Activated?.Invoke(this, EventArgs.Empty);
                break;

            case WM_CONTEXTMENU:
                int x = unchecked((short)(e.WParam & 0xFFFF));
                int y = unchecked((short)((e.WParam >> 16) & 0xFFFF));
                MenuRequested?.Invoke(this, new ScreenPoint(x, y));
                break;
        }
    }

    [DllImport("shell32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Shell_NotifyIconW(uint dwMessage, ref NotifyIconData lpData);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint RegisterWindowMessageW(string lpString);
}
