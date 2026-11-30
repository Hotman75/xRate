using System.Globalization;
using xRate.Core.Board;
using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Widgets;

namespace xRate.Core.Tests.Widgets;

/// <summary>Données communes des tests du widget (maquette A : 1 EUR = 1,0969 USD...).</summary>
internal static class WidgetTestData
{
    public static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");
    public static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");
    public static readonly CultureInfo Japanese = CultureInfo.GetCultureInfo("ja-JP");

    public static readonly DateTime Now = new(2026, 11, 29, 18, 0, 0, DateTimeKind.Utc);
    public static readonly CurrencyCode Eur = CurrencyCode.Parse("EUR");

    public static readonly FavoriteQuote Usd = Quote("USD", "US dollar", 1.0969, 0.4, 1.09, 1.10, 1.0969);
    public static readonly FavoriteQuote Gbp = Quote("GBP", "British pound", 0.835, -1.2);
    public static readonly FavoriteQuote Jpy = Quote("JPY", "Japanese yen", 164.25, 0.0);
    public static readonly FavoriteQuote Chf = Quote("CHF", "Swiss franc", 0.93, null);
    public static readonly FavoriteQuote Irr = Quote("IRR", "Iranian rial", 2142851, null);
    public static readonly FavoriteQuote Xau = Quote("XAU", "Gold", 0.0003857, null);
    public static readonly FavoriteQuote Unknown = Quote("CAD", "Canadian dollar", null, null);

    public static readonly IReadOnlyList<FavoriteQuote> Seven = [Usd, Gbp, Jpy, Chf, Irr, Xau, Unknown];

    public static FavoriteQuote Quote(string code, string name, double? rate, double? change, params double[] sparkline)
    {
        var info = new CurrencyInfo(CurrencyCode.Parse(code), name, CurrencyKind.Fiat, null);
        RateSeries? series = sparkline.Length == 0
            ? null
            : new RateSeries(Eur, info.Code,
                [.. sparkline.Select((v, i) => new RatePoint(new DateOnly(2026, 11, 22).AddDays(i), v))], IsStale: false);
        return new FavoriteQuote(info, rate, rate, change, series);
    }

    /// <summary>Entrée par défaut : Frankfurter, taux du 29/11, synchro il y a 2 min.</summary>
    public static WidgetCardInput Input(WidgetSize size, IReadOnlyList<FavoriteQuote>? quotes = null, double amount = 1) =>
        new(size, Eur, amount, quotes ?? Seven, "Frankfurter", new DateOnly(2026, 11, 29), Now.AddMinutes(-2), Now);

    /// <summary>Remplace les espaces insécables (séparateurs ICU) par des espaces simples.</summary>
    public static string Spaces(string text) => text.Replace(' ', ' ').Replace(' ', ' ');
}
