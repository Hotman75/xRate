using xRate.Core.Settings;

namespace xRate.Presentation.Hotkeys;

/// <summary>
/// One global shortcut of the app (phase 7b): RegisterHotKey identifier and where its binding is stored in the
/// preferences. <see cref="Compact"/> (id 1, <see cref="CompactPreferences"/>) and <see cref="Clipboard"/>
/// (id 2, <see cref="ClipboardHotkeyPreferences"/>).
/// </summary>
/// <param name="Id">Identifier passed to <c>IGlobalHotkey.Register</c> (unique per slot).</param>
/// <param name="Read">Binding of the slot in the preferences.</param>
public sealed record HotkeySlot(int Id, Func<AppPreferences, HotkeyBinding> Read)
{
    /// <summary>Compact mode shortcut (Ctrl+Alt+X by default), same id as <see cref="HotkeyController.HotkeyId"/>.</summary>
    public static HotkeySlot Compact { get; } = new(
        HotkeyController.HotkeyId,
        p => new HotkeyBinding(p.Compact.HotkeyEnabled, p.Compact.HotkeyModifiers, p.Compact.HotkeyKey));

    /// <summary>"Convert clipboard shortcut" (Ctrl+Alt+C, off by default).</summary>
    public static HotkeySlot Clipboard { get; } = new(
        2,
        p => new HotkeyBinding(p.ClipboardHotkey.Enabled, p.ClipboardHotkey.Modifiers, p.ClipboardHotkey.Key));
}
