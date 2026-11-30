namespace xRate.Core.Settings;

/// <summary>Modifiers of the global hotkey (same values as Win32 RegisterHotKey MOD_*).</summary>
[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Alt = 0x1,
    Control = 0x2,
    Shift = 0x4,
    Win = 0x8
}
