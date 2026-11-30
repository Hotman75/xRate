using System.Globalization;
using System.Text;
using xRate.Core.Helpers;

namespace xRate.Core.Currencies;

/// <summary>
/// Common currency names ("dollars", "livres sterling", "bitcoin") and query connectors
/// ("to", "en", "nach", "→", "换成") used by the natural-language query parser.
/// Case- and accent-insensitive; plurals accepted (a trailing 's' is ignored on words of 4+ letters).
/// </summary>
/// <remarks>
/// <para>Names are provided in English and French. Connectors cover the 7 UI languages.</para>
/// <para>Documented ambiguities:</para>
/// <list type="bullet">
/// <item>"dollar" alone and "$" mean USD (as <see cref="CurrencyMapper"/> does today); other dollars need
/// their qualifier ("canadian dollar", "dollar canadien") or their code.</item>
/// <item>"pound" / "livre" alone mean GBP.</item>
/// <item>"argent" alone is ambiguous in French (money / silver): it is NOT mapped; silver is "silver",
/// "once d'argent" or XAG. Same for "franc", "peso", "dirham", "dinar", "couronne", "krone", "crown", "rial", "riyal":
/// see <see cref="IsAmbiguous"/>.</item>
/// <item>"or" (French for gold) means XAU.</item>
/// </list>
/// </remarks>
public static class CurrencyAliases
{
    /// <summary>Names per code, written naturally (accents, singular); keys are normalized when the table is built.</summary>
    private static readonly (string Code, string[] Names)[] NameTable =
    {
        ("USD", new[] { "dollar", "us dollar", "american dollar", "dollar us", "dollar americain", "buck" }),
        ("EUR", new[] { "euro" }),
        ("GBP", new[] { "pound", "pound sterling", "british pound", "sterling", "livre", "livre sterling", "livre britannique" }),
        ("JPY", new[] { "yen", "japanese yen", "yen japonais" }),
        ("CHF", new[] { "swiss franc", "franc suisse" }),
        ("CAD", new[] { "canadian dollar", "dollar canadien" }),
        ("AUD", new[] { "australian dollar", "dollar australien" }),
        ("NZD", new[] { "new zealand dollar", "dollar néozélandais" }),
        ("HKD", new[] { "hong kong dollar", "dollar de hong kong" }),
        ("SGD", new[] { "singapore dollar", "dollar de singapour" }),
        ("CNY", new[] { "yuan", "renminbi", "rmb", "chinese yuan", "yuan chinois" }),
        ("INR", new[] { "rupee", "indian rupee", "roupie", "roupie indienne" }),
        ("RUB", new[] { "ruble", "rouble", "russian ruble", "rouble russe" }),
        ("KRW", new[] { "won", "korean won", "won coréen" }),
        ("MXN", new[] { "mexican peso", "peso mexicain" }),
        ("BRL", new[] { "real", "reais", "brazilian real", "réal", "réal brésilien", "real brésilien" }),
        ("TRY", new[] { "lira", "turkish lira", "livre turque" }),
        ("ZAR", new[] { "rand" }),
        ("SEK", new[] { "swedish krona", "couronne suédoise" }),
        ("NOK", new[] { "norwegian krone", "couronne norvégienne" }),
        ("DKK", new[] { "danish krone", "couronne danoise" }),
        ("CZK", new[] { "czech koruna", "couronne tchèque" }),
        ("PLN", new[] { "zloty" }),
        ("HUF", new[] { "forint" }),
        ("ILS", new[] { "shekel", "sheqel" }),
        ("THB", new[] { "baht" }),
        ("MAD", new[] { "moroccan dirham", "dirham marocain" }),
        ("AED", new[] { "emirati dirham", "uae dirham", "dirham émirati" }),
        ("BTC", new[] { "bitcoin" }),
        ("ETH", new[] { "ether", "ethereum" }),
        ("USDT", new[] { "tether" }),
        ("USDC", new[] { "usd coin" }),
        ("SOL", new[] { "solana" }),
        ("XRP", new[] { "ripple" }),
        ("LTC", new[] { "litecoin" }),
        ("ADA", new[] { "cardano" }),
        ("XAU", new[] { "gold", "gold ounce", "ounce of gold", "or", "once d'or", "once or" }),
        ("XAG", new[] { "silver", "silver ounce", "ounce of silver", "once d'argent" }),
        ("XPT", new[] { "platinum", "platine", "once de platine" }),
        ("XPD", new[] { "palladium", "once de palladium" }),
    };

    /// <summary>Words that name several currencies: never mapped, reported as ambiguous.</summary>
    private static readonly string[] AmbiguousTable =
    {
        "argent", "franc", "peso", "dirham", "dinar", "couronne", "krone", "krona", "crown", "rial", "riyal",
    };

    /// <summary>Connectors written as whole words ("100 usd to eur"), compared case- and accent-insensitively.</summary>
    private static readonly string[] WordConnectorTable =
    {
        "to", "in", "into",     // en (and de "in")
        "en", "vers",           // fr (and es "en")
        "nach",                 // de
        "a",                    // es (and fr "à")
        "para", "em",           // es, pt-BR
    };

    /// <summary>Connectors matched anywhere, even glued to other text ("100usd→eur", "100美元换成欧元"). Longest first.</summary>
    private static readonly string[] GluedConnectorTable =
    {
        "->", "=>", "→", "=", "＝",
        "换成", "到",            // zh-Hans
        "に",                   // ja
    };

    /// <summary>Symbols not listed by <see cref="CurrencyMapper"/>.</summary>
    private static readonly Dictionary<string, string> ExtraSymbols = new(StringComparer.Ordinal)
    {
        { "₿", "BTC" },
        { "Ξ", "ETH" },
    };

    private static readonly Dictionary<string, CurrencyCode> Names;
    private static readonly HashSet<string> Ambiguous;
    private static readonly HashSet<string> WordConnectors;

    static CurrencyAliases()
    {
        Names = new Dictionary<string, CurrencyCode>(StringComparer.Ordinal);
        int maxWords = 1;
        foreach (var (code, names) in NameTable)
        {
            var parsed = CurrencyCode.Parse(code);
            foreach (string name in names)
            {
                string key = NameKey(name);
                Names.TryAdd(key, parsed);
                maxWords = Math.Max(maxWords, key.Split(' ').Length);
            }
        }
        MaxWords = maxWords;

        Ambiguous = new HashSet<string>(AmbiguousTable.Select(NameKey), StringComparer.Ordinal);
        WordConnectors = new HashSet<string>(WordConnectorTable.Select(NormalizeWord), StringComparer.Ordinal);
    }

    /// <summary>Largest number of words in a name ("dollar de hong kong" = 4).</summary>
    public static int MaxWords { get; }

    /// <summary>
    /// Code for a currency name, single or multi-word ("Dollars", "livres sterling", "once d'or").
    /// Does not handle codes ("usd") or symbols ("$"): see <see cref="TryGetSymbol"/>.
    /// </summary>
    public static bool TryGetCode(string? name, out CurrencyCode code)
    {
        code = default;
        if (string.IsNullOrWhiteSpace(name)) return false;
        return Names.TryGetValue(NameKey(name), out code);
    }

    /// <summary>True for a word that names several currencies ("argent", "franc", "peso"): not mapped on purpose.</summary>
    public static bool IsAmbiguous(string? name) =>
        !string.IsNullOrWhiteSpace(name) && Ambiguous.Contains(NameKey(name));

    /// <summary>True for a connector written as a word ("to", "en", "nach", "para"…), case- and accent-insensitive.</summary>
    public static bool IsConnector(string? word) =>
        !string.IsNullOrWhiteSpace(word)
        && (WordConnectors.Contains(NormalizeWord(word.Trim())) || GluedConnectorTable.Contains(word.Trim(), StringComparer.Ordinal));

    /// <summary>
    /// Length of the glued connector ("→", "=", "->", "换成", "に"…) starting at <paramref name="index"/>; 0 when none.
    /// </summary>
    public static int MatchGluedConnector(string text, int index)
    {
        ArgumentNullException.ThrowIfNull(text);
        foreach (string connector in GluedConnectorTable)
        {
            if (index + connector.Length <= text.Length
                && string.CompareOrdinal(text, index, connector, 0, connector.Length) == 0)
            {
                return connector.Length;
            }
        }
        return 0;
    }

    /// <summary>
    /// Code for a currency symbol: "€", "$" (USD), "£", "R$", "kr", "₿"… (symbols of <see cref="CurrencyMapper"/>
    /// plus ₿ and Ξ). At most 2 characters.
    /// </summary>
    public static bool TryGetSymbol(string? symbol, out CurrencyCode code)
    {
        code = default;
        if (string.IsNullOrWhiteSpace(symbol)) return false;
        string trimmed = symbol.Trim();
        if (trimmed.Length > 2) return false;

        if (ExtraSymbols.TryGetValue(trimmed, out string? extra)) return CurrencyCode.TryParse(extra, out code);

        // CurrencyMapper.Normalize returns the mapped code for a known symbol, the uppercased input otherwise.
        string normalized = CurrencyMapper.Normalize(trimmed);
        if (normalized.Equals(trimmed, StringComparison.OrdinalIgnoreCase)) return false;
        return CurrencyCode.TryParse(normalized, out code);
    }

    /// <summary>Lowercase, no Latin diacritics, typographic apostrophe → '\''.</summary>
    internal static string NormalizeWord(string word)
    {
        string decomposed = word.Replace('’', '\'').ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (char c in decomposed)
        {
            // Only Latin combining diacritics (U+0300–U+036F): kana voicing marks must survive.
            if (c is >= '̀' and <= 'ͯ') continue;
            builder.Append(c);
        }
        return builder.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>Lookup key of a name: normalized words, trailing plural 's' dropped on words of 4+ letters, single spaces.</summary>
    private static string NameKey(string name)
    {
        string[] words = name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < words.Length; i++)
        {
            string word = NormalizeWord(words[i]);
            if (word.Length > 3 && word[^1] == 's') word = word[..^1];
            words[i] = word;
        }
        return string.Join(' ', words);
    }
}
