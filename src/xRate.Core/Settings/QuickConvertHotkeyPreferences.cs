using System.Text.Json.Serialization;

namespace xRate.Core.Settings;

/// <summary>"Quick convert shortcut". Off by default.</summary>
public sealed class QuickConvertHotkeyPreferences
{
    /// <summary>Default key: K (VK_K = 0x4B).</summary>
    public const int DefaultKey = 'K';

    public bool Enabled { get; set; }

    /// <summary>Default: Ctrl+Alt. Tolerant reading (<see cref="HotkeyModifiersJsonConverter"/>): an unknown value reads as Ctrl+Alt.</summary>
    [JsonConverter(typeof(HotkeyModifiersJsonConverter))]
    public HotkeyModifiers Modifiers { get; set; } = HotkeyModifiers.Control | HotkeyModifiers.Alt;

    /// <summary>Virtual-key code of the shortcut. Default: <see cref="DefaultKey"/>.</summary>
    public int Key { get; set; } = DefaultKey;
}
