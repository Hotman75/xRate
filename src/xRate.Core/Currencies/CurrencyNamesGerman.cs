namespace xRate.Core.Currencies;

/// <summary>German currency names for <see cref="CurrencyAliases"/>.</summary>
/// <remarks>
/// <para>Adjectives are declined ("kanadischer Dollar", "in kanadischen Dollar", "die schwedische Krone"):
/// every adjective of <see cref="Qualified"/> is expanded with the endings -e, -er, -en and -es.</para>
/// <para>"Franken" alone means CHF (other francs are "CFA-Franc" in German). "Krone"/"Kronen" alone are ambiguous.</para>
/// </remarks>
internal static class CurrencyNamesGerman
{
    /// <summary>Names written as they are.</summary>
    private static readonly (string Code, string[] Names)[] Plain =
    {
        ("USD", new[] { "us dollar" }),
        ("GBP", new[] { "pfund", "pfund sterling" }),
        ("CHF", new[] { "franken", "schweizer franken" }),
        ("HKD", new[] { "hongkong dollar" }),
        ("SGD", new[] { "singapur dollar" }),
        ("NZD", new[] { "neuseeland dollar" }),
        ("INR", new[] { "rupie", "rupien" }),
        ("RUB", new[] { "rubel" }),
        ("ILS", new[] { "schekel", "neuer schekel" }),
        ("XAU", new[] { "goldunze" }),
        ("XAG", new[] { "silber", "silberunze" }),
        ("XPT", new[] { "platin" }),
    };

    /// <summary>Adjective stem (without ending) + noun: "kanadisch" + "dollar" gives "kanadischer dollar"…</summary>
    private static readonly (string Code, string Stem, string Noun)[] Qualified =
    {
        ("USD", "amerikanisch", "dollar"),
        ("GBP", "britisch", "pfund"),
        ("JPY", "japanisch", "yen"),
        ("CAD", "kanadisch", "dollar"),
        ("AUD", "australisch", "dollar"),
        ("NZD", "neuseeländisch", "dollar"),
        ("CNY", "chinesisch", "yuan"),
        ("INR", "indisch", "rupie"),
        ("INR", "indisch", "rupien"),
        ("RUB", "russisch", "rubel"),
        ("KRW", "südkoreanisch", "won"),
        ("KRW", "koreanisch", "won"),
        ("MXN", "mexikanisch", "peso"),
        ("BRL", "brasilianisch", "real"),
        ("TRY", "türkisch", "lira"),
        ("ZAR", "südafrikanisch", "rand"),
        ("SEK", "schwedisch", "krone"),
        ("SEK", "schwedisch", "kronen"),
        ("NOK", "norwegisch", "krone"),
        ("NOK", "norwegisch", "kronen"),
        ("DKK", "dänisch", "krone"),
        ("DKK", "dänisch", "kronen"),
        ("CZK", "tschechisch", "krone"),
        ("CZK", "tschechisch", "kronen"),
        ("ISK", "isländisch", "krone"),
        ("ISK", "isländisch", "kronen"),
        ("PLN", "polnisch", "zloty"),
        ("HUF", "ungarisch", "forint"),
    };

    private static readonly string[] Endings = { "e", "er", "en", "es" };

    /// <summary>Words naming several currencies in German.</summary>
    public static readonly string[] Ambiguous = { "kronen" };

    /// <summary>All German names, adjectives declined.</summary>
    public static (string Code, string[] Names)[] Names { get; } = Build();

    private static (string Code, string[] Names)[] Build()
    {
        var names = new List<(string Code, string[] Names)>(Plain);
        foreach (var (code, stem, noun) in Qualified)
        {
            names.Add((code, Endings.Select(ending => stem + ending + " " + noun).ToArray()));
        }
        return names.ToArray();
    }
}
