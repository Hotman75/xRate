using xRate.Core.Currencies;
using xRate.Core.History;

namespace xRate.Core.Tests.Board;

/// <summary>Devises et taux de la maquette A (1 EUR = 1,0969 USD...).</summary>
internal static class BoardTestData
{
    public static readonly CurrencyCode Eur = CurrencyCode.Parse("EUR");
    public static readonly CurrencyCode Usd = CurrencyCode.Parse("USD");

    public static readonly CurrencyInfo UsDollar = new(Usd, "US dollar", CurrencyKind.Fiat, "$");
    public static readonly CurrencyInfo Pound = new(CurrencyCode.Parse("GBP"), "British pound", CurrencyKind.Fiat, "£");
    public static readonly CurrencyInfo Yen = new(CurrencyCode.Parse("JPY"), "Japanese yen", CurrencyKind.Fiat, "¥");
    public static readonly CurrencyInfo Franc = new(CurrencyCode.Parse("CHF"), "Swiss franc", CurrencyKind.Fiat, "CHF");
    public static readonly CurrencyInfo Gold = new(CurrencyCode.Parse("XAU"), "Gold", CurrencyKind.Metal, null);
    public static readonly CurrencyInfo Euro = new(Eur, "Euro", CurrencyKind.Fiat, "€");

    public static readonly IReadOnlyList<CurrencyInfo> Favorites = [UsDollar, Pound, Yen, Franc, Gold];

    private static readonly Dictionary<string, double> EurRates = new()
    {
        ["USD"] = 1.0969, ["GBP"] = 0.8350, ["JPY"] = 164.2496, ["CHF"] = 0.9300, ["XAU"] = 0.00038568,
    };

    /// <summary>Taux depuis EUR uniquement ; null sinon.</summary>
    public static double? RateOf(string from, string to) =>
        from == "EUR" && EurRates.TryGetValue(to, out var r) ? r : null;

    /// <summary>Série quotidienne de <paramref name="values"/> se terminant le 29/11/2026.</summary>
    public static RateSeries Series(CurrencyCode @base, CurrencyCode quote, params double[] values)
    {
        var last = new DateOnly(2026, 11, 29);
        var points = new RatePoint[values.Length];
        for (int i = 0; i < values.Length; i++) points[i] = new RatePoint(last.AddDays(i - values.Length + 1), values[i]);
        return new RateSeries(@base, quote, points, IsStale: false);
    }
}
