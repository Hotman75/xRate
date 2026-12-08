using System.Text.Json;
using System.Text.Json.Serialization;

namespace xRate.Core.Settings;

/// <summary>
/// Tolerant JSON converter of <see cref="ClipboardHotkeyPreferences.Modifiers"/> and
/// <see cref="QuickConvertHotkeyPreferences.Modifiers"/> (a [Flags] enum, written as the string
/// enum converter does: <c>"Alt, Control"</c>, <c>"None"</c>). Reading accepts a combination of defined names (any case,
/// comma separated) or a number made of defined bits; anything else (name added by a later version, hand edit, null,
/// object, array) reads as <see cref="Fallback"/> (Ctrl+Alt, the default) instead of failing the whole preferences.json.
/// <see cref="TolerantEnumJsonConverter{TEnum}"/> does not fit: it refuses combinations.
/// No reflection: instantiated by the source generator (<c>[JsonConverter]</c> on the property). Public: the
/// source-generated contexts of other assemblies (PreferencesCopyJsonContext of Presentation) must see it.
/// </summary>
public sealed class HotkeyModifiersJsonConverter : JsonConverter<HotkeyModifiers>
{
    /// <summary>Value read for anything unknown: the default modifiers.</summary>
    internal const HotkeyModifiers Fallback = HotkeyModifiers.Control | HotkeyModifiers.Alt;

    /// <summary>Every defined bit.</summary>
    internal const HotkeyModifiers Known = HotkeyModifiers.Alt | HotkeyModifiers.Control | HotkeyModifiers.Shift | HotkeyModifiers.Win;

    public override bool HandleNull => true;

    public override HotkeyModifiers Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.String:
                return ParseNames(reader.GetString());

            case JsonTokenType.Number:
                return reader.TryGetInt32(out int value) && value >= 0 && ((HotkeyModifiers)value & ~Known) == 0
                    ? (HotkeyModifiers)value
                    : Fallback;

            case JsonTokenType.Null:
                return Fallback;

            default:
                reader.Skip(); // object or array: skipped whole
                return Fallback;
        }
    }

    /// <summary>Unknown bits are dropped; the text is the one of the string enum converter (<c>"Alt, Control"</c>).</summary>
    public override void Write(Utf8JsonWriter writer, HotkeyModifiers value, JsonSerializerOptions options) =>
        writer.WriteStringValue((value & Known).ToString());

    /// <summary>Defined names only, separated by commas: a numeric part ("3") or an unknown name gives the fallback.</summary>
    private static HotkeyModifiers ParseNames(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return Fallback;

        var result = HotkeyModifiers.None;
        foreach (string part in text.Split(','))
        {
            string name = part.Trim();
            if (name.Length == 0 || !char.IsLetter(name[0])
                || !Enum.TryParse(name, ignoreCase: true, out HotkeyModifiers flag) || !Enum.IsDefined(flag))
            {
                return Fallback;
            }
            result |= flag;
        }
        return result;
    }
}
