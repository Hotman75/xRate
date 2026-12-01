using System.Globalization;
using xRate.Core.Currencies;
using xRate.Presentation.Palette;

namespace xRate.Presentation.Tests.Palette;

/// <summary>
/// Shared data of the palette tests: v1 baseline hypotheses (settings.json absent → EUR / USD,
/// docs/v2/captures/phase7/baseline-v1.txt) and fixed rates (base EUR, fixture of 30/11/2026, TRY made up).
/// </summary>
internal static class PaletteFixtures
{
    public static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");
    public static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

    public static readonly CurrencyCode Eur = CurrencyCode.Parse("EUR");
    public static readonly CurrencyCode Usd = CurrencyCode.Parse("USD");
    public static readonly CurrencyCode Gbp = CurrencyCode.Parse("GBP");
    public static readonly CurrencyCode Jpy = CurrencyCode.Parse("JPY");
    public static readonly CurrencyCode Chf = CurrencyCode.Parse("CHF");
    public static readonly CurrencyCode Btc = CurrencyCode.Parse("BTC");

    /// <summary>Amount of each currency for 1 EUR.</summary>
    private static readonly Dictionary<string, double> PerEur = new(StringComparer.Ordinal)
    {
        ["EUR"] = 1,
        ["USD"] = 1.0968,
        ["GBP"] = 0.8541,
        ["JPY"] = 165.20,
        ["CHF"] = 0.9372,
        ["TRY"] = 45.62,
        ["BTC"] = 1.0968 / 60151.3656,
        ["XAU"] = 1.0968 / 3591.7084,
        ["USDT"] = 1 / 0.9109,
    };

    public static PaletteContext Context(CultureInfo? culture = null) =>
        new(culture ?? En, Eur, Usd, EnglishPaletteTexts.Instance);

    /// <summary>Cross rates through EUR; null for an unknown code.</summary>
    public static double? Rate(string from, string to) =>
        PerEur.TryGetValue(from, out double f) && PerEur.TryGetValue(to, out double t) ? t / f : null;

    public static readonly PaletteRateLookup Rates = Rate;

    /// <summary>No rate at all.</summary>
    public static readonly PaletteRateLookup NoRates = (_, _) => null;

    public static PaletteFavoritesState Favorites(params string[] codes) =>
        new(true, Eur, codes.Select(CurrencyCode.Parse).ToList(), 12);

    public static PaletteFavoritesState Unavailable(params string[] codes) =>
        new(false, Eur, codes.Select(CurrencyCode.Parse).ToList(), 12);

    /// <summary>Action names of a menu, in order.</summary>
    public static string[] Names(IReadOnlyList<PaletteAction> actions) => actions.Select(a => a.Name).ToArray();

    /// <summary>The v1 menu, with or without Refresh rates.</summary>
    public static string[] V1Menu(bool withRefresh) => withRefresh
        ? ["Supported Currencies", "Settings", "Desktop App", "Refresh rates"]
        : ["Supported Currencies", "Settings", "Desktop App"];
}
