namespace xRate.Core.Settings;

/// <summary>Preferences of the compact (always on top) mode.</summary>
public sealed class CompactPreferences
{
    /// <summary>
    /// Obsolete since 2.0: the compact window lists every displayed currency (at most 6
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

    /// <summary>
    /// Width chosen by resizing the compact window, logical pixels; null = automatic (fixed default width).
    /// Saved together with <see cref="Height"/>.
    /// </summary>
    public int? Width { get; set; }

    /// <summary>
    /// Height chosen by resizing the compact window, logical pixels; null = automatic (follows the number of
    /// currencies, 1 to 6 visible lines).
    /// </summary>
    public int? Height { get; set; }

    /// <summary>Smallest width the user can give the compact window (its default width).</summary>
    public const int MinWidth = 300;

    /// <summary>Largest saved width.</summary>
    public const int MaxWidth = 1200;

    /// <summary>Smallest height: title bar, input line and one currency line.</summary>
    public const int MinHeight = 118;

    /// <summary>Largest saved height.</summary>
    public const int MaxHeight = 2000;
}
