using xRate.Presentation.Localization;

namespace xRate.Presentation.Text.Resources;

/// <summary>
/// Choice between the <c>_One</c> and <c>_Other</c> resw variants (docs/v2/PHASE8.md §2.6, CLDR cardinal rules of
/// the 7 languages): 1 in English, German and Spanish; 0 and 1 in French and Brazilian Portuguese; never in Japanese
/// and Chinese (both variants are identical there).
/// </summary>
public static class PluralRule
{
    /// <summary>True when <paramref name="count"/> takes the <c>_One</c> variant in <paramref name="languageTag"/>.</summary>
    public static bool IsOne(int count, string languageTag) => LanguageTag.Primary(languageTag) switch
    {
        "ja" or "zh" => false,
        "fr" => count is 0 or 1,
        "pt" => IsPortugalTag(languageTag) ? count == 1 : count is 0 or 1,
        _ => count == 1,
    };

    /// <summary>European Portuguese keeps "one" for 1 only (CLDR pt-PT); pt and pt-BR use 0 and 1.</summary>
    private static bool IsPortugalTag(string tag) =>
        tag.Trim().Replace('_', '-').StartsWith("pt-PT", StringComparison.OrdinalIgnoreCase);
}
