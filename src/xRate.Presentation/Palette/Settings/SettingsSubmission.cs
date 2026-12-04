using System.Text.Json;
using xRate.Core.Currencies;

namespace xRate.Presentation.Palette.Settings;

/// <summary>
/// Typed reading of the inputs submitted by the extension settings form (docs/v2/PHASE11-EXT.md V1): JSON object
/// <c>{"DefaultFrom":"EUR","DefaultTo":"USD"}</c> (ids of the two <c>Input.ChoiceSet</c>). Never throws: unreadable
/// inputs give a non-valid <see cref="Status"/>. Reads with <see cref="JsonDocument"/> (no reflection, AOT-compatible).
/// </summary>
/// <param name="Status">Outcome; codes are set only when <see cref="SettingsSubmissionStatus.Valid"/>.</param>
/// <param name="DefaultFrom">Default source currency submitted.</param>
/// <param name="DefaultTo">Default target currency submitted.</param>
/// <param name="InvalidValue">Value refused for <see cref="SettingsSubmissionStatus.InvalidCode"/>, as received; null otherwise.</param>
public sealed record SettingsSubmission(
    SettingsSubmissionStatus Status, CurrencyCode DefaultFrom, CurrencyCode DefaultTo, string? InvalidValue = null)
{
    /// <summary>Id of the source-currency field of the card (v1 name, kept).</summary>
    public const string FromInputId = "DefaultFrom";

    /// <summary>Id of the target-currency field of the card (v1 name, kept).</summary>
    public const string ToInputId = "DefaultTo";

    /// <summary>True when both codes can be saved.</summary>
    public bool IsValid => Status == SettingsSubmissionStatus.Valid;

    /// <summary>
    /// Reads <paramref name="inputs"/>; each code must parse (<see cref="CurrencyCode.TryParse"/>) and be one of
    /// <paramref name="choices"/> (the codes the form offered, current values included). Same code twice is accepted (v1).
    /// </summary>
    public static SettingsSubmission Parse(string? inputs, IReadOnlyList<SettingsChoice> choices)
    {
        ArgumentNullException.ThrowIfNull(choices);
        if (string.IsNullOrWhiteSpace(inputs)) return Failure(SettingsSubmissionStatus.InvalidInput);

        string? from, to;
        try
        {
            using JsonDocument document = JsonDocument.Parse(inputs);
            if (document.RootElement.ValueKind != JsonValueKind.Object) return Failure(SettingsSubmissionStatus.InvalidInput);
            from = ReadString(document.RootElement, FromInputId);
            to = ReadString(document.RootElement, ToInputId);
        }
        catch (JsonException)
        {
            return Failure(SettingsSubmissionStatus.InvalidInput);
        }

        if (string.IsNullOrWhiteSpace(from) || string.IsNullOrWhiteSpace(to)) return Failure(SettingsSubmissionStatus.MissingValue);
        if (!TryCode(from, choices, out CurrencyCode fromCode)) return Failure(SettingsSubmissionStatus.InvalidCode, from);
        if (!TryCode(to, choices, out CurrencyCode toCode)) return Failure(SettingsSubmissionStatus.InvalidCode, to);

        return new SettingsSubmission(SettingsSubmissionStatus.Valid, fromCode, toCode);
    }

    /// <summary>
    /// Toast text of a refused submission: "“XYZ” isn't a valid currency code" for <see cref="SettingsSubmissionStatus.InvalidCode"/>,
    /// "Couldn't save settings" otherwise; null when <see cref="IsValid"/>.
    /// </summary>
    public string? ErrorMessage(IPaletteTexts texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        return Status switch
        {
            SettingsSubmissionStatus.Valid => null,
            SettingsSubmissionStatus.InvalidCode => texts.FavoriteInvalidCode(InvalidValue ?? string.Empty),
            _ => texts.SettingsSaveFailed,
        };
    }

    private static SettingsSubmission Failure(SettingsSubmissionStatus status, string? invalidValue = null) =>
        new(status, default, default, invalidValue);

    /// <summary>String value of <paramref name="name"/> (exact name first, then case-insensitive); null when absent or not a string.</summary>
    private static string? ReadString(JsonElement root, string name)
    {
        if (root.TryGetProperty(name, out JsonElement exact)) return exact.ValueKind == JsonValueKind.String ? exact.GetString() : null;

        foreach (JsonProperty property in root.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString() : null;
            }
        }
        return null;
    }

    private static bool TryCode(string text, IReadOnlyList<SettingsChoice> choices, out CurrencyCode code) =>
        CurrencyCode.TryParse(text, out code) && SettingsChoices.Contains(choices, code);
}
