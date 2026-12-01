using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace xRate.App.Interop;

/// <summary>
/// Fenêtre Win32 de premier niveau, jamais affichée, qui reçoit les messages du raccourci global (WM_HOTKEY),
/// de l'icône de notification (message de rappel) et la diffusion « TaskbarCreated » (d'où le choix d'une
/// fenêtre de premier niveau : une fenêtre HWND_MESSAGE ne reçoit pas les messages diffusés).
/// À créer, utiliser et libérer sur le thread UI : les messages sont alors distribués sur ce thread.
/// </summary>
public sealed class HiddenWindow : IDisposable
{
    private const uint WS_EX_TOOLWINDOW = 0x00000080;
    private const uint WS_OVERLAPPED = 0x00000000;
    private const uint WM_NCDESTROY = 0x0082;

    private static int s_instanceCounter;

    // Délégué natif gardé vivant par ce champ tant que la fenêtre existe.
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
        // Nom unique : plusieurs instances possibles dans le processus (tests, fenêtres futures).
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
            // RegisterClassEx copie le nom : le tampon peut être libéré tout de suite.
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

    /// <summary>Handle de la fenêtre (0 après <see cref="Dispose"/>).</summary>
    public nint Handle => _hwnd;

    /// <summary>
    /// Chaque message reçu (thread UI). Les exceptions des abonnés sont interceptées et journalisées :
    /// elles ne doivent jamais traverser la frontière native.
    /// </summary>
    public event EventHandler<HiddenWindowMessageEventArgs>? MessageReceived;

    /// <summary>Détruit la fenêtre et désenregistre sa classe. À appeler sur le thread UI.</summary>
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
