using System.Globalization;

namespace xRate.Presentation.Localization;

/// <summary>
/// Culture of numbers and dates (docs/v2/PHASE8.md §2.2): no forced language → Windows regional format; forced
/// language of the same language as the regional format → regional format (keeps the user's choices, e.g. fr-CH);
/// forced language different → culture of that language (consistent screens, phase 9 screenshots).
/// </summary>
public static class FormatCulturePolicy
{
    /// <param name="languageOverride"><c>LanguageOverride</c> of the preferences (or demo <c>--lang</c>); null or
    /// blank = system default.</param>
    /// <param name="regional">Windows regional format (<see cref="CultureInfo.CurrentCulture"/> read at startup).</param>
    public static CultureInfo Resolve(string? languageOverride, CultureInfo regional)
    {
        ArgumentNullException.ThrowIfNull(regional);
        if (string.IsNullOrWhiteSpace(languageOverride)) return regional;
        if (LanguageTag.SameLanguage(languageOverride, regional.Name)) return regional;

        string? name = LanguageCatalog.Find(languageOverride)?.FormatCulture;
        try
        {
            if (name is not null) return CultureInfo.GetCultureInfo(name);

            var culture = CultureInfo.GetCultureInfo(languageOverride.Trim());
            return culture.IsNeutralCulture ? CultureInfo.CreateSpecificCulture(culture.Name) : culture;
        }
        catch (CultureNotFoundException)
        {
            return regional;
        }
    }
}
