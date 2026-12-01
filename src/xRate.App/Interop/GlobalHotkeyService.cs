using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;

namespace xRate.App.Interop;

/// <summary>
/// <see cref="IGlobalHotkey"/> par RegisterHotKey sur la <see cref="HiddenWindow"/> (MOD_NOREPEAT toujours ajouté).
/// <see cref="Pressed"/> est levé sur le thread de la fenêtre cachée, c'est-à-dire le thread UI.
/// Thread UI uniquement.
/// </summary>
public sealed class GlobalHotkeyService : IGlobalHotkey, IDisposable
{
    private const uint WM_HOTKEY = 0x0312;
    private const uint MOD_NOREPEAT = 0x4000;
    private const int ERROR_HOTKEY_ALREADY_REGISTERED = 1409;

    // Plage autorisée aux applications pour l'identifiant de RegisterHotKey.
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
    /// Enregistre ou remplace le raccourci <paramref name="id"/>. L'éventuel enregistrement précédent est retiré
    /// avant la tentative : en cas d'échec, c'est à l'appelant de restaurer l'ancien (HotkeyController).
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

    /// <summary>Retire tous les raccourcis et se désabonne de la fenêtre (ne libère pas la fenêtre).</summary>
    public void Dispose()
    {
        if (_disposed) return;
        foreach (int id in new List<int>(_registered))
            Unregister(id);
        _window.MessageReceived -= OnMessage;
        Pressed = null;
        _disposed = true;
    }

    /// <summary>HotkeyModifiers → MOD_* (mêmes valeurs) + MOD_NOREPEAT ; les bits inconnus sont ignorés.</summary>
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
