using System.Globalization;
using xRate.Core.Currencies;

namespace xRate.Core.Parsing;

/// <summary>
/// Magnitude words and abbreviations typed after a number: "5k", "1.5 m", "2 lakh", "3 crore", "100万", "2億",
/// "5 Mio.", "3 Mrd.", "2 млн", "10 thousand", "4 milliards". Case- and accent-insensitive.
/// </summary>
/// <remarks>
/// <para>Decisions on ambiguous words (documented, tested):</para>
/// <list type="bullet">
/// <item>"m" / "M" is a million (not the Roman thousand of some financial reports), "b" a billion (10^9),
/// "t" a trillion (10^12). The single letters are accepted glued ("5m") or separated ("5 m usd"): no currency code,
/// name, symbol or connector is a single Latin letter among k, m, b, t. Separated, they also require a currency
/// named elsewhere in the query (<see cref="QueryMagnitudeResolver"/>): "100 m" alone is the start of "100 mxn".</item>
/// <item>"billion" and "trillion" follow the culture: short scale (10^9, 10^12) by default, long scale
/// (10^12, 10^18) in the cultures that use it (fr, de, es, it, nl, pt-PT…). Unambiguous forms do not depend on the
/// culture: "milliard", "Milliarde", "millardo", "bilhão" (10^9), "billón", "Billionen", "trilhão", "bilião" (10^12).</item>
/// <item>"mil" is a thousand in Spanish and Portuguese cultures only (English slang reads it as a million): not
/// recognized elsewhere.</item>
/// <item>"兆" is 10^12 (Japanese and financial Chinese usage), "万"/"萬" 10^4, "亿"/"億" 10^8, "千" 10^3.</item>
/// <item>"cr" and "mm" are not recognized (too short and too ambiguous); "crore" and "lakh"/"lac" are.</item>
/// </list>
/// <para>The parser only uses these words right after a number, and only when the word is not already a
/// currency, a connector or an ambiguous currency word: <c>100kr</c> stays 100 SEK, <c>5mxn</c> stays 5 MXN.</para>
/// </remarks>
internal static class MagnitudeSuffixes
{
    /// <summary>Marker exponent for "billion": 9 or 12 depending on the culture.</summary>
    private const int Billion = -1;

    /// <summary>Marker exponent for "trillion": 12 or 18 depending on the culture.</summary>
    private const int Trillion = -2;

    /// <summary>Marker exponent for "mil": 3 in Spanish and Portuguese cultures, not recognized elsewhere.</summary>
    private const int IberianThousand = -3;

    private static readonly (string Word, int Exponent)[] Table =
    {
        // Abbreviations (en and international).
        ("k", 3), ("m", 6), ("mn", 6), ("b", 9), ("bn", 9), ("t", 12), ("tn", 12),
        // en
        ("thousand", 3), ("thousands", 3), ("million", 6), ("millions", 6),
        ("billion", Billion), ("billions", Billion), ("trillion", Trillion), ("trillions", Trillion),
        // fr
        ("mille", 3), ("milliard", 9), ("milliards", 9), ("md", 9), ("mds", 9),
        // de
        ("tsd", 3), ("tausend", 3), ("mio", 6), ("millionen", 6), ("mrd", 9), ("milliarde", 9), ("milliarden", 9),
        ("billionen", 12),
        // es
        ("mil", IberianThousand), ("millón", 6), ("millones", 6), ("millardo", 9), ("millardos", 9),
        ("billón", 12), ("billones", 12),
        // pt
        ("milhão", 6), ("milhões", 6), ("bilhão", 9), ("bilhões", 9), ("trilhão", 12), ("trilhões", 12),
        ("bilião", 12), ("biliões", 12),
        // Indian numbering
        ("lakh", 5), ("lakhs", 5), ("lac", 5), ("lacs", 5), ("crore", 7), ("crores", 7),
        // ja, zh-Hans, zh-Hant
        ("千", 3), ("万", 4), ("萬", 4), ("亿", 8), ("億", 8), ("兆", 12),
        // ru
        ("тыс", 3), ("млн", 6), ("млрд", 9), ("трлн", 12),
    };

    /// <summary>Abbreviations usually written with a final dot ("Mio.", "Mrd.", "Tsd.", "млн.").</summary>
    private static readonly string[] DottedTable = { "tsd", "mio", "mrd", "md", "mds", "тыс", "млн", "млрд", "трлн" };

    /// <summary>Languages using the long scale (billion = 10^12).</summary>
    private static readonly string[] LongScaleLanguages =
    {
        "fr", "de", "es", "it", "nl", "pl", "sv", "da", "nb", "nn", "no", "fi", "cs", "sk", "hu", "ro", "hr", "sl", "ca",
    };

    private static readonly Dictionary<string, int> Exponents = BuildExponents();
    private static readonly HashSet<string> Dotted = new(DottedTable.Select(CurrencyAliases.NormalizeWord), StringComparer.Ordinal);

    /// <summary>Length of the longest entry, for the longest-first prefix search.</summary>
    public static int MaxLength { get; } = Table.Max(e => e.Word.Length);

    /// <summary>
    /// Power of ten of <paramref name="word"/> in <paramref name="culture"/> ("k" → 3, "lakh" → 5, "Mio." → 6);
    /// false for any other word.
    /// </summary>
    public static bool TryGetExponent(string? word, CultureInfo culture, out int exponent)
    {
        ArgumentNullException.ThrowIfNull(culture);
        exponent = 0;
        if (string.IsNullOrWhiteSpace(word)) return false;

        string key = word.Trim();
        if (key.Length > 1 && key[^1] == '.')
        {
            key = key[..^1];
            if (!Dotted.Contains(CurrencyAliases.NormalizeWord(key))) return false;
        }
        if (!Exponents.TryGetValue(CurrencyAliases.NormalizeWord(key), out int value)) return false;

        exponent = value switch
        {
            Billion => IsLongScale(culture) ? 12 : 9,
            Trillion => IsLongScale(culture) ? 18 : 12,
            IberianThousand => culture.TwoLetterISOLanguageName is "es" or "pt" ? 3 : 0,
            _ => value,
        };
        return exponent > 0;
    }

    /// <summary>True for the single-letter abbreviations k, m, b, t (any case).</summary>
    public static bool IsSingleLetter(string? word) =>
        word is { Length: 1 } && "kmbtKMBT".Contains(word[0], StringComparison.Ordinal);

    /// <summary>True for an abbreviation that may end with a dot ("Mio", "Mrd", "Tsd").</summary>
    public static bool AcceptsTrailingDot(string word) =>
        !string.IsNullOrEmpty(word) && Dotted.Contains(CurrencyAliases.NormalizeWord(word));

    /// <summary>Multiplier written with ASCII digits only ("1000"), readable in every culture.</summary>
    public static string Multiplier(int exponent) => "1" + new string('0', exponent);

    private static bool IsLongScale(CultureInfo culture)
    {
        string language = culture.TwoLetterISOLanguageName;
        // Brazilian Portuguese (and the neutral "pt", Brazilian by default) uses the short scale.
        if (language == "pt") return culture.Name is not ("pt" or "pt-BR");
        return LongScaleLanguages.Contains(language, StringComparer.Ordinal);
    }

    private static Dictionary<string, int> BuildExponents()
    {
        var exponents = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var (word, exponent) in Table) exponents.TryAdd(CurrencyAliases.NormalizeWord(word), exponent);
        return exponents;
    }
}
