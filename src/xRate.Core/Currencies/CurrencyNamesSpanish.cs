namespace xRate.Core.Currencies;

/// <summary>Spanish currency names for <see cref="CurrencyAliases"/>.</summary>
/// <remarks>
/// <para>Plurals in "-es" ("dólares", "yenes", "dólares canadienses") are found by <see cref="CurrencyAliases"/>.</para>
/// <para>Same choices as English and French: "dólar" alone is USD, "libra" alone is GBP, "rupia" alone is INR.
/// "plata" (silver, but also money in Latin America), "franco", "corona" and "peso" alone are ambiguous.</para>
/// </remarks>
internal static class CurrencyNamesSpanish
{
    public static readonly (string Code, string[] Names)[] Names =
    {
        ("USD", new[] { "dólar", "dólar estadounidense", "dólar americano" }),
        ("GBP", new[] { "libra", "libra esterlina", "libra británica" }),
        ("JPY", new[] { "yen japonés" }),
        ("CHF", new[] { "franco suizo" }),
        ("CAD", new[] { "dólar canadiense" }),
        ("AUD", new[] { "dólar australiano" }),
        ("NZD", new[] { "dólar neozelandés" }),
        ("HKD", new[] { "dólar de hong kong" }),
        ("SGD", new[] { "dólar de singapur", "dólar singapurense" }),
        ("CNY", new[] { "yuan chino" }),
        ("INR", new[] { "rupia", "rupia india" }),
        ("RUB", new[] { "rublo", "rublo ruso" }),
        ("KRW", new[] { "won surcoreano", "won coreano" }),
        ("MXN", new[] { "peso mexicano" }),
        ("ARS", new[] { "peso argentino" }),
        ("CLP", new[] { "peso chileno" }),
        ("COP", new[] { "peso colombiano" }),
        ("PHP", new[] { "peso filipino" }),
        ("UYU", new[] { "peso uruguayo" }),
        ("BRL", new[] { "real brasileño" }),
        ("TRY", new[] { "lira turca" }),
        ("ZAR", new[] { "rand sudafricano" }),
        ("SEK", new[] { "corona sueca" }),
        ("NOK", new[] { "corona noruega" }),
        ("DKK", new[] { "corona danesa" }),
        ("CZK", new[] { "corona checa" }),
        ("ISK", new[] { "corona islandesa" }),
        ("PLN", new[] { "esloti", "zloti" }),
        ("HUF", new[] { "forinto" }),
        ("ILS", new[] { "séquel", "nuevo séquel" }),
        ("MAD", new[] { "dírham marroquí" }),
        ("AED", new[] { "dírham emiratí" }),
        ("XAU", new[] { "oro", "onza de oro" }),
        ("XAG", new[] { "onza de plata" }),
        ("XPT", new[] { "platino", "onza de platino" }),
        ("XPD", new[] { "paladio", "onza de paladio" }),
    };

    /// <summary>Words naming several currencies (or money) in Spanish.</summary>
    public static readonly string[] Ambiguous = { "plata", "franco", "corona" };
}
