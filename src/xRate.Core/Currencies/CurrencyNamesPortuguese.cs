namespace xRate.Core.Currencies;

/// <summary>Brazilian Portuguese currency names for <see cref="CurrencyAliases"/>.</summary>
/// <remarks>
/// <para>Plurals in "-es" ("dólares", "dólares canadenses") are found by <see cref="CurrencyAliases"/>;
/// "reais" is listed by the English and French table.</para>
/// <para>Same choices as the other languages: "dólar" alone is USD, "libra" alone is GBP, "rúpia" alone is INR.
/// "prata" only means silver in Portuguese: XAG. "franco" and "coroa" alone are ambiguous.</para>
/// </remarks>
internal static class CurrencyNamesPortuguese
{
    public static readonly (string Code, string[] Names)[] Names =
    {
        ("USD", new[] { "dólar americano", "dólar estadunidense" }),
        ("GBP", new[] { "libra esterlina", "libra britânica" }),
        ("JPY", new[] { "iene", "iene japonês" }),
        ("CHF", new[] { "franco suíço" }),
        ("CAD", new[] { "dólar canadense" }),
        ("AUD", new[] { "dólar australiano" }),
        ("NZD", new[] { "dólar neozelandês" }),
        ("SGD", new[] { "dólar de singapura" }),
        ("CNY", new[] { "yuan chinês" }),
        ("INR", new[] { "rúpia", "rupia indiana", "rúpia indiana" }),
        ("RUB", new[] { "rublo russo" }),
        ("KRW", new[] { "won sul coreano" }),
        ("ARS", new[] { "peso argentino" }),
        ("UYU", new[] { "peso uruguaio" }),
        ("BRL", new[] { "real brasileiro" }),
        ("ZAR", new[] { "rand sul africano" }),
        ("SEK", new[] { "coroa sueca" }),
        ("NOK", new[] { "coroa norueguesa" }),
        ("DKK", new[] { "coroa dinamarquesa" }),
        ("CZK", new[] { "coroa checa", "coroa tcheca" }),
        ("ISK", new[] { "coroa islandesa" }),
        ("HUF", new[] { "florim", "florim húngaro" }),
        ("ILS", new[] { "novo shekel" }),
        ("MAD", new[] { "dirham marroquino" }),
        ("XAU", new[] { "ouro", "onça de ouro" }),
        ("XAG", new[] { "prata", "onça de prata" }),
        ("XPT", new[] { "platina", "onça de platina" }),
        ("XPD", new[] { "paládio", "onça de paládio" }),
    };

    /// <summary>Words naming several currencies in Portuguese.</summary>
    public static readonly string[] Ambiguous = { "coroa" };
}
