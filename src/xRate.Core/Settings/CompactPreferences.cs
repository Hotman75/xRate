namespace xRate.Core.Settings;

/// <summary>Preferences of the compact (always on top) mode.</summary>
public sealed class CompactPreferences
{
    /// <summary>Number of favorites shown in compact mode.</summary>
    public int RowCount { get; set; } = 3;

    public bool HotkeyEnabled { get; set; } = true;

    /// <summary>Default: Ctrl+Alt.</summary>
    public HotkeyModifiers HotkeyModifiers { get; set; } = HotkeyModifiers.Control | HotkeyModifiers.Alt;

    /// <summary>Virtual-key code of the hotkey. Default: X (VK_X = 0x58).</summary>
    public int HotkeyKey { get; set; } = 'X';

    /// <summary>Last placement of the compact window; null = default position.</summary>
    public WindowPlacement? Placement { get; set; }

    public bool AlwaysOnTop { get; set; } = true;
}
