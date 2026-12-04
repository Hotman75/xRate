using System.Text.Json;
using xRate.Presentation.Localization;

namespace xRate.Presentation.Palette;

/// <summary>
/// Language chosen in the app (<c>LanguageOverride</c> of preferences.json), applied to the extension at startup
/// (docs/v2/PHASE11-EXT.md Q4, V10). Pure, no I/O: the extension reads the file, this class reads the text.
/// </summary>
/// <remarks>
/// Only the <c>LanguageOverride</c> field is read (<see cref="JsonDocument"/>, no reflection, AOT-compatible), so an
/// unknown value elsewhere in the file (newer app) never hides it. Never throws.
/// </remarks>
public static class PaletteLanguageOverride
{
    /// <summary>Name of the field in preferences.json (property name of <c>AppPreferences.LanguageOverride</c>).</summary>
    public const string FieldName = "LanguageOverride";

    /// <summary>
    /// Tag of one of the 7 interface languages (<see cref="LanguageCatalog"/>: "fr-FR", "zh-Hans"…) chosen in
    /// <paramref name="preferencesJson"/>; null when the text is absent or unreadable, the field is absent, null, blank
    /// ("System default") or names a language xRate does not offer.
    /// </summary>
    public static string? FromPreferencesJson(string? preferencesJson)
    {
        if (string.IsNullOrWhiteSpace(preferencesJson)) return null;

        try
        {
            using JsonDocument document = JsonDocument.Parse(preferencesJson, new JsonDocumentOptions
            {
                AllowTrailingCommas = true,
                CommentHandling = JsonCommentHandling.Skip,
            });
            if (document.RootElement.ValueKind != JsonValueKind.Object) return null;
            return Resolve(ReadString(document.RootElement));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Tag of the interface language matching <paramref name="languageOverride"/> ("fr" → "fr-FR"); null otherwise.</summary>
    public static string? Resolve(string? languageOverride) =>
        string.IsNullOrWhiteSpace(languageOverride) ? null : LanguageCatalog.Find(languageOverride)?.Tag;

    /// <summary>String value of the field (exact name first, then case-insensitive); null when absent or not a string.</summary>
    private static string? ReadString(JsonElement root)
    {
        if (root.TryGetProperty(FieldName, out JsonElement exact)) return exact.ValueKind == JsonValueKind.String ? exact.GetString() : null;

        foreach (JsonProperty property in root.EnumerateObject())
        {
            if (string.Equals(property.Name, FieldName, StringComparison.OrdinalIgnoreCase))
            {
                return property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString() : null;
            }
        }
        return null;
    }
}
