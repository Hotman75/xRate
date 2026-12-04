namespace xRate.Presentation.Localization;

/// <summary>Parts of a BCP-47 tag ("pt-BR", "zh-Hans", "fr_FR"), without any culture lookup.</summary>
internal static class LanguageTag
{
    /// <summary>Primary language subtag in lower case ("pt" for "pt-BR"); empty for null or blank.</summary>
    public static string Primary(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return string.Empty;
        string trimmed = tag.Trim();
        int end = trimmed.IndexOfAny(['-', '_']);
        return (end < 0 ? trimmed : trimmed[..end]).ToLowerInvariant();
    }

    /// <summary>True when both tags have the same primary language subtag ("fr-FR" and "fr-CH").</summary>
    public static bool SameLanguage(string? a, string? b)
    {
        string primary = Primary(a);
        return primary.Length > 0 && string.Equals(primary, Primary(b), StringComparison.Ordinal);
    }
}
