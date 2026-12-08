using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Presentation.Palette;

namespace xRateExt.Items;

/// <summary>Maps a platform-free <see cref="PaletteShortcut"/> to the Command Palette <see cref="KeyChord"/>.</summary>
internal static class KeyChordMapper
{
    /// <summary>
    /// Chord of <paramref name="shortcut"/> (never the Windows key; scan code left to the host). Named arguments: the
    /// Toolkit order is ctrl, alt, shift.
    /// </summary>
    public static KeyChord Map(PaletteShortcut shortcut) =>
        KeyChordHelpers.FromModifiers(
            ctrl: shortcut.Ctrl,
            alt: shortcut.Alt,
            shift: shortcut.Shift,
            win: false,
            vkey: shortcut.VirtualKey,
            scanCode: 0);
}
