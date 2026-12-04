using xRate.Core.Settings;

namespace xRate.Presentation.Hotkeys;

/// <summary>Global shortcut read from the preferences: activation, modifiers and virtual key.</summary>
/// <param name="Enabled">Shortcut turned on.</param>
/// <param name="Modifiers">Modifier keys.</param>
/// <param name="Key">Virtual-key code.</param>
public readonly record struct HotkeyBinding(bool Enabled, HotkeyModifiers Modifiers, int Key);
