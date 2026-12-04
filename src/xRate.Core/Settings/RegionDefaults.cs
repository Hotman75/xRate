using System.Globalization;
using xRate.Core.Services;

namespace xRate.Core.Settings;

/// <summary>
/// Source currency and 3 suggested favorites by Windows region (first launch).
/// Table for about thirty countries; falls back to the region's currency + USD/EUR/GBP.
/// </summary>
public static class RegionDefaults
{
    /// <summary>Number of suggested favorites per region.</summary>
    public const int SuggestionCount = 3;

    /// <summary>
    /// Favorites kept on a fresh install (no v1 settings): the first suggestions only, so the welcome and the fitted
    /// window stay short. A v1 upgrade keeps its v1 favorite plus all <see cref="SuggestionCount"/> suggestions.
    /// </summary>
    public const int FreshInstallFavoriteCount = 2;

    private static readonly string[] EuroFavorites = ["USD", "GBP", "CHF"];

    private static readonly string[] FallbackFavorites = ["USD", "EUR", "GBP", "JPY"];

    private static readonly Dictionary<string, RegionSuggestion> Table = new(StringComparer.OrdinalIgnoreCase)
    {
        // Zone euro.
        ["FR"] = new("EUR", EuroFavorites),
        ["DE"] = new("EUR", EuroFavorites),
        ["ES"] = new("EUR", EuroFavorites),
        ["IT"] = new("EUR", EuroFavorites),
        ["NL"] = new("EUR", EuroFavorites),
        ["BE"] = new("EUR", EuroFavorites),
        ["AT"] = new("EUR", EuroFavorites),
        ["PT"] = new("EUR", EuroFavorites),
        ["IE"] = new("EUR", ["GBP", "USD", "CHF"]),
        ["FI"] = new("EUR", ["USD", "SEK", "GBP"]),
        ["GR"] = new("EUR", EuroFavorites),
        ["LU"] = new("EUR", EuroFavorites),

        // Europe hors euro.
        ["GB"] = new("GBP", ["EUR", "USD", "CHF"]),
        ["CH"] = new("CHF", ["EUR", "USD", "GBP"]),
        ["SE"] = new("SEK", ["EUR", "USD", "NOK"]),
        ["NO"] = new("NOK", ["EUR", "USD", "SEK"]),
        ["DK"] = new("DKK", ["EUR", "USD", "SEK"]),
        ["PL"] = new("PLN", ["EUR", "USD", "GBP"]),
        ["CZ"] = new("CZK", ["EUR", "USD", "PLN"]),
        ["HU"] = new("HUF", ["EUR", "USD", "GBP"]),
        ["TR"] = new("TRY", ["USD", "EUR", "GBP"]),
        ["UA"] = new("UAH", ["USD", "EUR", "PLN"]),
        ["RU"] = new("RUB", ["USD", "EUR", "CNY"]),

        // Americas.
        ["US"] = new("USD", ["EUR", "GBP", "CAD"]),
        ["CA"] = new("CAD", ["USD", "EUR", "GBP"]),
        ["MX"] = new("MXN", ["USD", "EUR", "CAD"]),
        ["BR"] = new("BRL", ["USD", "EUR", "ARS"]),
        ["AR"] = new("ARS", ["USD", "EUR", "BRL"]),

        // Asie-Pacifique.
        ["JP"] = new("JPY", ["USD", "EUR", "CNY"]),
        ["CN"] = new("CNY", ["USD", "HKD", "EUR"]),
        ["HK"] = new("HKD", ["USD", "CNY", "EUR"]),
        ["KR"] = new("KRW", ["USD", "JPY", "CNY"]),
        ["IN"] = new("INR", ["USD", "EUR", "AED"]),
        ["SG"] = new("SGD", ["USD", "MYR", "EUR"]),
        ["MY"] = new("MYR", ["USD", "SGD", "EUR"]),
        ["TH"] = new("THB", ["USD", "EUR", "JPY"]),
        ["ID"] = new("IDR", ["USD", "SGD", "EUR"]),
        ["PH"] = new("PHP", ["USD", "JPY", "EUR"]),
        ["VN"] = new("VND", ["USD", "EUR", "JPY"]),
        ["AU"] = new("AUD", ["USD", "NZD", "EUR"]),
        ["NZ"] = new("NZD", ["AUD", "USD", "EUR"]),

        // Middle East and Africa.
        ["AE"] = new("AED", ["USD", "EUR", "INR"]),
        ["SA"] = new("SAR", ["USD", "EUR", "AED"]),
        ["IL"] = new("ILS", ["USD", "EUR", "GBP"]),
        ["MA"] = new("MAD", ["EUR", "USD", "GBP"]),
        ["ZA"] = new("ZAR", ["USD", "EUR", "GBP"]),
    };

    /// <summary>Regions with an explicit entry (two-letter ISO codes).</summary>
    public static IReadOnlyCollection<string> KnownRegions => Table.Keys;

    /// <summary>Suggestion for a Windows region.</summary>
    public static RegionSuggestion For(RegionInfo region)
    {
        ArgumentNullException.ThrowIfNull(region);
        return For(region.TwoLetterISORegionName, region.ISOCurrencySymbol);
    }

    /// <summary>
    /// Suggestion for a two-letter region code. <paramref name="regionCurrency"/> is used for
    /// regions missing from the table (fallback source); USD when unknown.
    /// </summary>
    public static RegionSuggestion For(string? twoLetterRegion, string? regionCurrency = null)
    {
        if (twoLetterRegion != null && Table.TryGetValue(twoLetterRegion.Trim(), out var known))
            return known;

        string? currency = regionCurrency?.Trim().ToUpperInvariant();
        string source = CurrencyService.IsValidCurrencyCode(currency) ? currency! : "USD";

        var favorites = FallbackFavorites
            .Where(code => !string.Equals(code, source, StringComparison.OrdinalIgnoreCase))
            .Take(SuggestionCount)
            .ToArray();
        return new RegionSuggestion(source, favorites);
    }
}
