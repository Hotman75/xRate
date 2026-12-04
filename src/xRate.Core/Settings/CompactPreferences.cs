namespace xRate.Core.Settings;

/// <summary>Preferences of the compact (always on top) mode.</summary>
public sealed class CompactPreferences
{
    /// <summary>
    /// Obsolete since 2.0 R5 (docs/v2/RETOURS-TESTS.md §7): the compact window lists every displayed currency (at most 6
    /// visible lines, then it scrolls) and ignores this value. Kept, read and written for compatibility (older files,
    /// older versions); not marked [Obsolete] so the JSON source generator and the sanitizer keep handling it silently.
    /// </summary>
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
