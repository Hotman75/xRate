namespace xRate.Core.Currencies;

/// <summary>
/// Display name of a currency in an interface language (docs/v2/PHASE8.md T10). Applied when the catalog is read
/// (<see cref="LocalizedCurrencyCatalog"/>), never stored in currencies.json (<see cref="CatalogCacheFile"/>, shared
/// with the extension). Implementations never throw.
/// </summary>
public interface ICurrencyNameLocalizer
{
    /// <summary>
    /// Name of <paramref name="currency"/> in <paramref name="languageTag"/> ("fr-FR", "ja-JP", "zh-Hans");
    /// <see cref="CurrencyInfo.Name"/> (English) when the language is English, unknown or blank, or when no localized
    /// name exists (crypto assets, some metals).
    /// </summary>
    string GetName(CurrencyInfo currency, string? languageTag);
}
