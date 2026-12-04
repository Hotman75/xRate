using System.Globalization;
using xRate.Core.Currencies;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Text;
using xRate.Presentation.Text.Resources;

namespace xRate.Presentation.Localization;

/// <summary>
/// Language of the interface texts, used for what follows them outside the resw files (currency names, T10).
/// </summary>
public static class TextsLanguage
{
    /// <summary>English tag returned for <see cref="EnglishAppTexts"/>.</summary>
    public const string English = "en-US";

    /// <summary>
    /// <see cref="ResourceAppTexts.LanguageTag"/> for resw texts; <see cref="English"/> for <see cref="EnglishAppTexts"/>
    /// (names stay consistent with English screens); otherwise the UI culture.
    /// </summary>
    public static string Of(IAppTexts texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        return texts switch
        {
            ResourceAppTexts resource when !string.IsNullOrWhiteSpace(resource.LanguageTag) => resource.LanguageTag,
            EnglishAppTexts => English,
            _ => CultureInfo.CurrentUICulture.Name is { Length: > 0 } name ? name : English,
        };
    }

    /// <summary>
    /// <paramref name="catalog"/> read with names in the language of <paramref name="texts"/>
    /// (<see cref="LocalizedCurrencyCatalog"/>; ICU, English when ICU has no name). Already localized: returned as is.
    /// </summary>
    /// <param name="localizer">Name source; null: ICU (<see cref="IcuCurrencyNameLocalizer.Shared"/>).</param>
    public static ICurrencyCatalog LocalizeCatalog(
        ICurrencyCatalog catalog, IAppTexts texts, ICurrencyNameLocalizer? localizer = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        if (catalog is LocalizedCurrencyCatalog) return catalog;
        return new LocalizedCurrencyCatalog(catalog, Of(texts), localizer);
    }
}
