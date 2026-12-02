namespace xRate.Presentation.Localization;

/// <summary>
/// The 7 interface languages (docs/v2/PHASE8.md §9.1): tags of the resw folders, English first (default language).
/// </summary>
public static class LanguageCatalog
{
    /// <summary>en-US, fr-FR, de-DE, es-ES, pt-BR, ja-JP, zh-Hans.</summary>
    public static IReadOnlyList<AppLanguage> All { get; } =
    [
        new("en-US", "English", "en-US"),
        new("fr-FR", "Français", "fr-FR"),
        new("de-DE", "Deutsch", "de-DE"),
        new("es-ES", "Español", "es-ES"),
        new("pt-BR", "Português (Brasil)", "pt-BR"),
        new("ja-JP", "日本語", "ja-JP"),
        new("zh-Hans", "中文(简体)", "zh-CN"),
    ];

    /// <summary>
    /// Language of <paramref name="tag"/>: exact tag first (case-insensitive), then the first language with the same
    /// primary subtag ("fr" or "fr-CH" give fr-FR); null when none.
    /// </summary>
    public static AppLanguage? Find(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return null;
        string trimmed = tag.Trim();
        foreach (var language in All)
        {
            if (string.Equals(language.Tag, trimmed, StringComparison.OrdinalIgnoreCase)) return language;
        }
        foreach (var language in All)
        {
            if (LanguageTag.SameLanguage(language.Tag, trimmed)) return language;
        }
        return null;
    }
}
