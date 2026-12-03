using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace xRate.Core.Settings;

/// <summary>
/// Tolerant JSON converter of an enum written by name (same text as <c>UseStringEnumConverter</c>). Reading accepts a
/// defined name (any case) or a defined number, as the string enum converter did; anything else (name added by a
/// later version, hand edit, null, object, array) reads as <see cref="Fallback"/> instead of failing the whole
/// preferences.json (which would fall back to the defaults and, in the app, write a .bak). Writing: the name of a
/// defined value, else the name of <see cref="Fallback"/>.
/// No reflection: derived non-generic converters are instantiated by the source generator (<c>[JsonConverter]</c> on a
/// property). Public: the source-generated contexts of other assemblies (PreferencesCopyJsonContext of Presentation)
/// must see the derived converters (SYSLIB1220 otherwise).
/// </summary>
public abstract class TolerantEnumJsonConverter<TEnum> : JsonConverter<TEnum>
    where TEnum : struct, Enum
{
    protected TolerantEnumJsonConverter(TEnum fallback) => Fallback = fallback;

    /// <summary>Value read for anything unknown.</summary>
    public TEnum Fallback { get; }

    public override bool HandleNull => true;

    public override TEnum Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.String:
                return ParseName(reader.GetString());

            case JsonTokenType.Number:
                return reader.TryGetInt64(out long number)
                    && Enum.TryParse(number.ToString(CultureInfo.InvariantCulture), out TEnum value)
                    && Enum.IsDefined(value) ? value : Fallback;

            case JsonTokenType.Null:
                return Fallback;

            default:
                reader.Skip(); // object or array: skipped whole
                return Fallback;
        }
    }

    public override void Write(Utf8JsonWriter writer, TEnum value, JsonSerializerOptions options) =>
        writer.WriteStringValue(Enum.IsDefined(value) ? value.ToString() : Fallback.ToString());

    /// <summary>A defined name only: a numeric string ("3") or a combination ("A, B") is not accepted.</summary>
    private TEnum ParseName(string? name)
    {
        string? trimmed = name?.Trim();
        if (!string.IsNullOrEmpty(trimmed) && char.IsLetter(trimmed[0]) && !trimmed.Contains(',')
            && Enum.TryParse(trimmed, ignoreCase: true, out TEnum parsed) && Enum.IsDefined(parsed))
        {
            return parsed;
        }
        return Fallback;
    }
}
