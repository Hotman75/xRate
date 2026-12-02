using System.Text.Json;
using System.Text.Json.Serialization;

namespace xRate.Core.Settings;

/// <summary>
/// Tolerant JSON converter of <see cref="FeePreset"/> (written by name). An unknown name or number (later version,
/// hand edit) reads as <see cref="FeePreset.Custom"/>, so the typed percent stays in use, instead of failing the whole
/// preferences.json (which would fall back to the defaults). <c>null</c> reads as <see cref="FeePreset.None"/>.
/// No reflection: instantiated by the source generator (<c>[JsonConverter]</c> on <see cref="FeePreferences.Preset"/>).
/// Public: the source-generated contexts of other assemblies (PreferencesCopyJsonContext of Presentation) must see it
/// (SYSLIB1220 otherwise, and the copy would lose the tolerance).
/// </summary>
public sealed class FeePresetJsonConverter : JsonConverter<FeePreset>
{
    /// <summary>Value of an unknown preset.</summary>
    internal const FeePreset Fallback = FeePreset.Custom;

    public override bool HandleNull => true;

    public override FeePreset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Null:
                return FeePreset.None;

            case JsonTokenType.String:
                string? name = reader.GetString();
                // Names only: a numeric string ("3") or a combination ("Visa, Bank") is not a preset.
                if (!string.IsNullOrWhiteSpace(name) && char.IsLetter(name.Trim()[0]) && !name.Contains(',')
                    && Enum.TryParse(name.Trim(), ignoreCase: true, out FeePreset parsed) && Enum.IsDefined(parsed))
                {
                    return parsed;
                }
                return Fallback;

            case JsonTokenType.Number:
                return reader.TryGetInt32(out int value) && Enum.IsDefined((FeePreset)value) ? (FeePreset)value : Fallback;

            default:
                reader.Skip(); // object or array: skipped whole
                return Fallback;
        }
    }

    public override void Write(Utf8JsonWriter writer, FeePreset value, JsonSerializerOptions options) =>
        writer.WriteStringValue(Enum.IsDefined(value) ? value.ToString() : nameof(FeePreset.None));
}
