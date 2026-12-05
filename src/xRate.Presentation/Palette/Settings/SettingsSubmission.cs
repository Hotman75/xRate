using System.Text.Json;
using xRate.Core.Currencies;
using xRate.Core.Settings;

namespace xRate.Presentation.Palette.Settings;

/// <summary>
/// Typed reading of the inputs submitted by the extension settings form: JSON object
/// <c>{"DefaultFrom":"EUR","DefaultTo":"USD","CopyDecimalSeparator":"Comma"}</c> (ids of the <c>Input.ChoiceSet</c>
/// fields; the separator is optional). Never throws: unreadable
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

    /// <summary>Id of the "decimal separator in copies" field of the card (values: names of <see cref="Core.Settings.CopyDecimalSeparator"/>).</summary>
    public const string CopySeparatorInputId = "CopyDecimalSeparator";

    /// <summary>
    /// Decimal separator of the copies submitted; null when the field is absent (older card) or not a string: nothing to
    /// save. An unknown name reads as <see cref="Core.Settings.CopyDecimalSeparator.Automatic"/>. Set only when valid.
    /// </summary>
    public CopyDecimalSeparator? CopyDecimalSeparator { get; init; }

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

        string? from, to, separator;
        try
        {
            using JsonDocument document = JsonDocument.Parse(inputs);
            if (document.RootElement.ValueKind != JsonValueKind.Object) return Failure(SettingsSubmissionStatus.InvalidInput);
            from = ReadString(document.RootElement, FromInputId);
            to = ReadString(document.RootElement, ToInputId);
            separator = ReadString(document.RootElement, CopySeparatorInputId);
        }
        catch (JsonException)
        {
            return Failure(SettingsSubmissionStatus.InvalidInput);
        }

        if (string.IsNullOrWhiteSpace(from) || string.IsNullOrWhiteSpace(to)) return Failure(SettingsSubmissionStatus.MissingValue);
        if (!TryCode(from, choices, out CurrencyCode fromCode)) return Failure(SettingsSubmissionStatus.InvalidCode, from);
        if (!TryCode(to, choices, out CurrencyCode toCode)) return Failure(SettingsSubmissionStatus.InvalidCode, to);

        return new SettingsSubmission(SettingsSubmissionStatus.Valid, fromCode, toCode)
        {
            CopyDecimalSeparator = separator is null ? null : ParseSeparator(separator),
        };
    }

    /// <summary>Card value of <paramref name="separator"/> (its name), as offered by the "decimal separator" list.</summary>
    public static string SeparatorValue(CopyDecimalSeparator separator) =>
        (Enum.IsDefined(separator) ? separator : Core.Settings.CopyDecimalSeparator.Automatic).ToString();

    /// <summary>A defined name (any case); anything else reads as Automatic.</summary>
    private static CopyDecimalSeparator ParseSeparator(string text)
    {
        string trimmed = text.Trim();
        return trimmed.Length > 0 && char.IsLetter(trimmed[0]) && !trimmed.Contains(',')
            && Enum.TryParse(trimmed, ignoreCase: true, out CopyDecimalSeparator parsed) && Enum.IsDefined(parsed)
            ? parsed
            : Core.Settings.CopyDecimalSeparator.Automatic;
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
