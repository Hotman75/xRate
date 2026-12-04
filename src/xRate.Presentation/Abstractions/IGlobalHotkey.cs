using xRate.Core.Settings;

namespace xRate.Presentation.Abstractions;

/// <summary>Global keyboard shortcut (RegisterHotKey on the app side).</summary>
public interface IGlobalHotkey
{
    /// <summary>Registers (or replaces) hotkey <paramref name="id"/>.</summary>
    /// <param name="id">Hotkey identifier.</param>
    /// <param name="modifiers">Touches modificatrices.</param>
    /// <param name="key">Win32 virtual key code (VK_*).</param>
    HotkeyRegistration Register(int id, HotkeyModifiers modifiers, int key);

    /// <summary>Removes hotkey <paramref name="id"/>; no effect when it is not registered.</summary>
    void Unregister(int id);

    /// <summary>Raised when a registered hotkey is pressed (argument: its identifier).</summary>
    event EventHandler<int>? Pressed;
}
