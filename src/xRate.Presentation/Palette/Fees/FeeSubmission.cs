using System.Globalization;
using System.Text.Json;
using xRate.Core.Settings;

namespace xRate.Presentation.Palette.Fees;

/// <summary>
/// Typed reading of the inputs submitted by the extension fee form (Lot E, E9): JSON object
/// <c>{"Preset":"Custom","CustomPercent":"1.5"}</c>. Never throws: unreadable inputs give a non-valid
/// <see cref="Status"/>. Reads with <see cref="JsonDocument"/> (no reflection, AOT-compatible).
/// </summary>
/// <param name="Status">Outcome; values are meaningful only when <see cref="FeeSubmissionStatus.Valid"/>.</param>
/// <param name="Preset">Preset submitted.</param>
/// <param name="CustomPercent">Custom percent (Custom preset only; 0 otherwise).</param>
public sealed record FeeSubmission(FeeSubmissionStatus Status, FeePreset Preset, double CustomPercent)
{
    /// <summary>Id of the preset list of the card.</summary>
    public const string PresetInputId = "Preset";

    /// <summary>Id of the custom percent field of the card.</summary>
    public const string CustomPercentInputId = "CustomPercent";

    /// <summary>True when the fee can be saved.</summary>
    public bool IsValid => Status == FeeSubmissionStatus.Valid;

    /// <summary>
    /// Reads <paramref name="inputs"/>: the preset must be a defined <see cref="FeePreset"/> name (case-insensitive); a
    /// Custom preset needs a finite percent in [<see cref="FeePreferences.MinPercent"/>, <see cref="FeePreferences.MaxPercent"/>]
    /// (invariant "1.5", or "1,5"; a JSON number is accepted too). The percent field is ignored for the other presets.
    /// </summary>
    public static FeeSubmission Parse(string? inputs)
    {
        if (string.IsNullOrWhiteSpace(inputs)) return Failure(FeeSubmissionStatus.InvalidInput);

        string? presetText;
        double? percent;
        try
        {
            using JsonDocument document = JsonDocument.Parse(inputs);
            if (document.RootElement.ValueKind != JsonValueKind.Object) return Failure(FeeSubmissionStatus.InvalidInput);
            presetText = Find(document.RootElement, PresetInputId) is { ValueKind: JsonValueKind.String } p ? p.GetString() : null;
            percent = Find(document.RootElement, CustomPercentInputId) is { } value ? ReadPercent(value) : null;
        }
        catch (JsonException)
        {
            return Failure(FeeSubmissionStatus.InvalidInput);
        }

        if (string.IsNullOrWhiteSpace(presetText)
            || !Enum.TryParse(presetText.Trim(), ignoreCase: true, out FeePreset preset)
            || !Enum.IsDefined(preset)
            || int.TryParse(presetText, NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
        {
            return Failure(FeeSubmissionStatus.InvalidInput);
        }

        if (preset != FeePreset.Custom) return new FeeSubmission(FeeSubmissionStatus.Valid, preset, 0);

        if (percent is not { } custom || !double.IsFinite(custom)
            || custom < FeePreferences.MinPercent || custom > FeePreferences.MaxPercent)
        {
            return new FeeSubmission(FeeSubmissionStatus.InvalidPercent, preset, 0);
        }
        return new FeeSubmission(FeeSubmissionStatus.Valid, preset, custom);
    }

    /// <summary>
    /// Toast text of a refused submission: "Enter a fee between -25% and 25%" for <see cref="FeeSubmissionStatus.InvalidPercent"/>,
    /// "Couldn't save the fee" otherwise; null when <see cref="IsValid"/>.
    /// </summary>
    public string? ErrorMessage(IPaletteTexts texts, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(texts);
        return Status switch
        {
            FeeSubmissionStatus.Valid => null,
            FeeSubmissionStatus.InvalidPercent => texts.FeeInvalid(
                PaletteAdjustments.FormatPercent(FeePreferences.MinPercent, culture),
                PaletteAdjustments.FormatPercent(FeePreferences.MaxPercent, culture)),
            _ => texts.FeeSaveFailed,
        };
    }

    private static FeeSubmission Failure(FeeSubmissionStatus status) => new(status, FeePreset.None, 0);

    /// <summary>Value of <paramref name="name"/> (exact name first, then case-insensitive); null when absent.</summary>
    private static JsonElement? Find(JsonElement root, string name)
    {
        if (root.TryGetProperty(name, out JsonElement exact)) return exact;
        foreach (JsonProperty property in root.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)) return property.Value;
        }
        return null;
    }

    private static double? ReadPercent(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Number) return value.TryGetDouble(out double number) ? number : null;
        if (value.ValueKind != JsonValueKind.String) return null;

        string text = (value.GetString() ?? string.Empty).Trim().TrimEnd('%').Trim().Replace(',', '.');
        if (text.Length == 0) return null;
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) ? parsed : null;
    }
}
