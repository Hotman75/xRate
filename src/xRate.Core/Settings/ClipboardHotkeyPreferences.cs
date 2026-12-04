using System.Text.Json.Serialization;

namespace xRate.Core.Settings;

/// <summary>"Convert clipboard shortcut" (phase 7b §2.3). Off by default, like its options.</summary>
public sealed class ClipboardHotkeyPreferences
{
    /// <summary>Default key: C (VK_C = 0x43).</summary>
    public const int DefaultKey = 'C';

    public bool Enabled { get; set; }

    /// <summary>Default: Ctrl+Alt. Tolerant reading (<see cref="HotkeyModifiersJsonConverter"/>): an unknown value reads as Ctrl+Alt.</summary>
    [JsonConverter(typeof(HotkeyModifiersJsonConverter))]
    public HotkeyModifiers Modifiers { get; set; } = HotkeyModifiers.Control | HotkeyModifiers.Alt;

    /// <summary>Virtual-key code of the shortcut. Default: <see cref="DefaultKey"/>.</summary>
    public int Key { get; set; } = DefaultKey;

    /// <summary>"Copy the result to the clipboard".</summary>
    public bool CopyResult { get; set; }

    /// <summary>"Convert the selected text" (simulated Ctrl+C before reading the clipboard).</summary>
    public bool UseSelection { get; set; }
}
