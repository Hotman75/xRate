namespace xRate.Presentation.Palette;

/// <summary>
/// Keyboard shortcut of a palette action, platform free: modifiers plus a Windows virtual-key code
/// (<paramref name="VirtualKey"/>, e.g. 0x43 for C). The extension maps it to a Command Palette <c>KeyChord</c>.
/// </summary>
public readonly record struct PaletteShortcut(bool Ctrl, bool Shift, bool Alt, int VirtualKey)
{
    /// <summary>Ctrl+Shift+<paramref name="virtualKey"/>.</summary>
    public static PaletteShortcut CtrlShift(int virtualKey) => new(Ctrl: true, Shift: true, Alt: false, virtualKey);
}
