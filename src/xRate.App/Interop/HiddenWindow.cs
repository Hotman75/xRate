using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace xRate.App.Interop;

/// <summary>
/// Top-level Win32 window, never shown, that receives the global shortcut messages (WM_HOTKEY),
/// the notification icon messages (callback message) and the "TaskbarCreated" broadcast (hence the choice of a
/// top-level window: an HWND_MESSAGE window does not receive broadcast messages).
/// Create, use and release on the UI thread: messages are then dispatched on that thread.
/// </summary>
public sealed class HiddenWindow : IDisposable
{
    private const uint WS_EX_TOOLWINDOW = 0x00000080;
    private const uint WS_OVERLAPPED = 0x00000000;
    private const uint WM_NCDESTROY = 0x0082;

    private static int s_instanceCounter;

    // Native delegate kept alive by this field as long as the window exists.
    private readonly WndProcDelegate _wndProc;
    private readonly string _className;
    private readonly nint _instance;
    private nint _hwnd;
    private bool _classRegistered;
    private bool _disposed;

    public HiddenWindow()
    {
        _wndProc = WindowProc;
        _instance = GetModuleHandleW(null);
        // Unique name: several instances possible in the process (tests, future windows).
        _className = $"xRate.HiddenWindow.{Environment.ProcessId}.{Interlocked.Increment(ref s_instanceCounter)}";

        nint classNamePtr = Marshal.StringToHGlobalUni(_className);
        try
        {
            var wc = new WNDCLASSEXW
            {
                cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
                hInstance = _instance,
                lpszClassName = classNamePtr,
            };
            if (RegisterClassExW(ref wc) == 0)
                throw new Win32Exception(Marshal.GetLastWin32Error(), "RegisterClassExW failed for the hidden window.");
            _classRegistered = true;
        }
        finally
        {
            // RegisterClassEx copies the name: the buffer can be freed right away.
            Marshal.FreeHGlobal(classNamePtr);
        }

        _hwnd = CreateWindowExW(WS_EX_TOOLWINDOW, _className, "xRate", WS_OVERLAPPED,
            0, 0, 0, 0, 0, 0, _instance, 0);
        if (_hwnd == 0)
        {
            int error = Marshal.GetLastWin32Error();
            UnregisterClassW(_className, _instance);
            _classRegistered = false;
            throw new Win32Exception(error, "CreateWindowExW failed for the hidden window.");
        }
    }

    /// <summary>Handle of the window (0 after <see cref="Dispose"/>).</summary>
    public nint Handle => _hwnd;

    /// <summary>
    /// Every received message (UI thread). Exceptions from subscribers are caught and logged:
    /// they must never cross the native boundary.
    /// </summary>
    public event EventHandler<HiddenWindowMessageEventArgs>? MessageReceived;

    /// <summary>Destroys the window and unregisters its class. Call on the UI thread.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        MessageReceived = null;

        if (_hwnd != 0)
        {
            DestroyWindow(_hwnd);
            _hwnd = 0;
        }

        if (_classRegistered)
        {
            UnregisterClassW(_className, _instance);
            _classRegistered = false;
        }

        GC.KeepAlive(_wndProc);
    }

    private nint WindowProc(nint hWnd, uint msg, nint wParam, nint lParam)
    {
        var handlers = MessageReceived;
        if (handlers is not null)
        {
            var args = new HiddenWindowMessageEventArgs(msg, wParam, lParam);
            try
            {
                handlers(this, args);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"HiddenWindow: message 0x{msg:X4} handler failed: {ex}");
            }

            if (args.Handled) return args.Result;
        }

        if (msg == WM_NCDESTROY && hWnd == _hwnd) _hwnd = 0;

        return DefWindowProcW(hWnd, msg, wParam, lParam);
    }

    private delegate nint WndProcDelegate(nint hWnd, uint msg, nint wParam, nint lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct WNDCLASSEXW
    {
        public uint cbSize;
        public uint style;
        public nint lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public nint hInstance;
        public nint hIcon;
        public nint hCursor;
        public nint hbrBackground;
        public nint lpszMenuName;
        public nint lpszClassName;
        public nint hIconSm;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern ushort RegisterClassExW(ref WNDCLASSEXW lpwcx);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterClassW(string lpClassName, nint hInstance);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint CreateWindowExW(uint dwExStyle, string lpClassName, string lpWindowName, uint dwStyle,
        int x, int y, int nWidth, int nHeight, nint hWndParent, nint hMenu, nint hInstance, nint lpParam);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyWindow(nint hWnd);

    [DllImport("user32.dll")]
    private static extern nint DefWindowProcW(nint hWnd, uint msg, nint wParam, nint lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint GetModuleHandleW(string? lpModuleName);
}
