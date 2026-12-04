using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;

namespace xRate.App.Interop;

/// <summary>
/// <see cref="IGlobalHotkey"/> through RegisterHotKey on the <see cref="HiddenWindow"/> (MOD_NOREPEAT always added).
/// <see cref="Pressed"/> is raised on the hidden window thread, i.e. the UI thread.
/// UI thread only.
/// </summary>
public sealed class GlobalHotkeyService : IGlobalHotkey, IDisposable
{
    private const uint WM_HOTKEY = 0x0312;
    private const uint MOD_NOREPEAT = 0x4000;
    private const int ERROR_HOTKEY_ALREADY_REGISTERED = 1409;

    // Range allowed to applications for the RegisterHotKey identifier.
    private const int MaxApplicationId = 0xBFFF;

    private const HotkeyModifiers KnownModifiers =
        HotkeyModifiers.Alt | HotkeyModifiers.Control | HotkeyModifiers.Shift | HotkeyModifiers.Win;

    private readonly HiddenWindow _window;
    private readonly HashSet<int> _registered = [];
    private bool _disposed;

    public GlobalHotkeyService(HiddenWindow window)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
        _window.MessageReceived += OnMessage;
    }

    public event EventHandler<int>? Pressed;

    /// <summary>
    /// Registers or replaces shortcut <paramref name="id"/>. Any previous registration is removed
    /// before the attempt: on failure, the caller must restore the old one (HotkeyController).
    /// </summary>
    public HotkeyRegistration Register(int id, HotkeyModifiers modifiers, int key)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (id < 0 || id > MaxApplicationId || key <= 0 || key > 0xFF || _window.Handle == 0)
            return HotkeyRegistration.Failed;

        Unregister(id);

        if (RegisterHotKey(_window.Handle, id, ToNativeModifiers(modifiers), (uint)key))
        {
            _registered.Add(id);
            return HotkeyRegistration.Registered;
        }

        return Marshal.GetLastWin32Error() == ERROR_HOTKEY_ALREADY_REGISTERED
            ? HotkeyRegistration.Conflict
            : HotkeyRegistration.Failed;
    }

    public void Unregister(int id)
    {
        if (!_registered.Remove(id)) return;
        if (_window.Handle != 0) UnregisterHotKey(_window.Handle, id);
    }

    /// <summary>Removes all shortcuts and unsubscribes from the window (does not release the window).</summary>
    public void Dispose()
    {
        if (_disposed) return;
        foreach (int id in new List<int>(_registered))
            Unregister(id);
        _window.MessageReceived -= OnMessage;
        Pressed = null;
        _disposed = true;
    }

    /// <summary>HotkeyModifiers → MOD_* (same values) + MOD_NOREPEAT; unknown bits are ignored.</summary>
    internal static uint ToNativeModifiers(HotkeyModifiers modifiers) =>
        (uint)(modifiers & KnownModifiers) | MOD_NOREPEAT;

    private void OnMessage(object? sender, HiddenWindowMessageEventArgs e)
    {
        if (e.Message != WM_HOTKEY) return;

        int id = (int)e.WParam;
        if (!_registered.Contains(id)) return;

        e.Handled = true;
        Pressed?.Invoke(this, id);
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(nint hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(nint hWnd, int id);
}
