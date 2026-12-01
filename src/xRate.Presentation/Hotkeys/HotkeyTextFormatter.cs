using System.Globalization;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Hotkeys;

/// <summary>
/// Texte d'un raccourci : « Ctrl + Alt + X ». Modificateurs dans l'ordre Windows (Win, Ctrl, Alt, Shift),
/// noms localisés via <see cref="IAppTexts.ModifierKeyName"/> ; noms de touches courants en anglais
/// (disposition US pour les touches de ponctuation).
/// </summary>
public static class HotkeyTextFormatter
{
    /// <summary>Séparateur entre les touches.</summary>
    public const string Separator = " + ";

    private static readonly HotkeyModifiers[] ModifierOrder =
        [HotkeyModifiers.Win, HotkeyModifiers.Control, HotkeyModifiers.Alt, HotkeyModifiers.Shift];

    /// <summary>« Ctrl + Alt + X » ; sans modificateur, le nom de la touche seul.</summary>
    public static string Format(HotkeyModifiers modifiers, int key, IAppTexts texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        var parts = new List<string>(5);
        foreach (var modifier in ModifierOrder)
        {
            if ((modifiers & modifier) == 0) continue;
            string name = texts.ModifierKeyName(modifier);
            if (!string.IsNullOrEmpty(name)) parts.Add(name);
        }
        parts.Add(KeyName(key));
        return string.Join(Separator, parts);
    }

    /// <summary>Nom d'une touche virtuelle (VK_*) : « X », « 7 », « F5 », « Space »… ; inconnue : « 0x5D ».</summary>
    public static string KeyName(int key) => key switch
    {
        >= 'A' and <= 'Z' => ((char)key).ToString(),
        >= '0' and <= '9' => ((char)key).ToString(),
        >= 0x60 and <= 0x69 => "Num " + (key - 0x60).ToString(CultureInfo.InvariantCulture),
        >= 0x70 and <= 0x87 => "F" + (key - 0x6F).ToString(CultureInfo.InvariantCulture),
        0x08 => "Backspace",
        0x09 => "Tab",
        0x0D => "Enter",
        0x13 => "Pause",
        0x14 => "Caps Lock",
        0x1B => "Esc",
        0x20 => "Space",
        0x21 => "Page Up",
        0x22 => "Page Down",
        0x23 => "End",
        0x24 => "Home",
        0x25 => "Left",
        0x26 => "Up",
        0x27 => "Right",
        0x28 => "Down",
        0x2C => "Print Screen",
        0x2D => "Insert",
        0x2E => "Delete",
        0x5D => "Menu",
        0x6A => "Num *",
        0x6B => "Num +",
        0x6D => "Num -",
        0x6E => "Num .",
        0x6F => "Num /",
        0x90 => "Num Lock",
        0x91 => "Scroll Lock",
        0xBA => ";",
        0xBB => "=",
        0xBC => ",",
        0xBD => "-",
        0xBE => ".",
        0xBF => "/",
        0xC0 => "`",
        0xDB => "[",
        0xDC => "\\",
        0xDD => "]",
        0xDE => "'",
        _ => "0x" + key.ToString("X2", CultureInfo.InvariantCulture),
    };
}
