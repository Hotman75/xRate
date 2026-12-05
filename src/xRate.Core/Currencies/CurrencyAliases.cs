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
/// <para>Names cover the 7 UI languages: English and French here, German, Spanish, Portuguese, Japanese and
/// Chinese in <see cref="CurrencyNamesGerman"/>, <see cref="CurrencyNamesSpanish"/>, <see cref="CurrencyNamesPortuguese"/>,
/// <see cref="CurrencyNamesJapanese"/> and <see cref="CurrencyNamesChinese"/> (on a shared key, English and French win).
/// Spanish and Portuguese "-es" plurals are accepted ("dólares", "yenes"). Connectors cover the 7 UI languages.</para>
/// <para>Documented ambiguities:</para>
/// <list type="bullet">
/// <item>"dollar" alone and "$" mean USD (as <see cref="CurrencyMapper"/> does today); other dollars need
/// their qualifier ("canadian dollar", "dollar canadien") or their code. Same for "Dollar", "dólar", "ドル", "美元".</item>
/// <item>"pound" / "livre" alone mean GBP; so do "Pfund", "libra" and "ポンド".</item>
/// <item>"plata" (es: silver, and money in Latin America), "franco", "corona", "coroa", "Kronen" and the Japanese and
/// Chinese words for peso, franc, krona, dinar, dirham and rial are ambiguous too. "prata" (pt) only means silver: XAG.
/// "Franken" (de) means CHF.</item>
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
        ("ARS", new[] { "argentine peso", "peso argentin" }),
        ("CLP", new[] { "chilean peso", "peso chilien" }),
        ("COP", new[] { "colombian peso", "peso colombien" }),
        ("PHP", new[] { "philippine peso", "peso philippin" }),
        ("UYU", new[] { "uruguayan peso", "peso uruguayen" }),
        ("IDR", new[] { "rupiah", "indonesian rupiah", "roupie indonésienne" }),
        ("ISK", new[] { "icelandic krona", "couronne islandaise" }),
        ("BRL", new[] { "real", "reais", "brazilian real", "réal", "réal brésilien", "real brésilien" }),
        ("TRY", new[] { "lira", "turkish lira", "livre turque" }),
        ("ZAR", new[] { "rand" }),
        ("SEK", new[] { "swedish krona", "couronne suédoise" }),
        ("NOK", new[] { "norwegian krone", "couronne norvégienne" }),
        ("DKK", new[] { "danish krone", "couronne danoise" }),
        ("CZK", new[] { "czech koruna", "couronne tchèque" }),
        ("PLN", new[] { "zloty", "złoty", "polish zloty", "zloty polonais" }),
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
        "nach", "zu", "auf",    // de
        "a",                    // es (and fr "à")
        "para", "em",           // es, pt-BR
        "pra",                  // pt-BR (colloquial "para")
    };

    /// <summary>Connectors matched anywhere, even glued to other text ("100usd→eur", "100美元换成欧元"). Longest first.</summary>
    private static readonly string[] GluedConnectorTable =
    {
        "兑换成", "换算成", "转换成", // zh-Hans
        "->", "=>",
        "兑换", "换算", "换成", "转成", // zh-Hans
        "→", "=", "＝",
        "兑", "到",              // zh-Hans
        "に", "へ",              // ja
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
        // English and French first: on a shared key, the first table wins.
        (string Code, string[] Names)[][] tables =
        {
            NameTable, CurrencyNamesGerman.Names, CurrencyNamesSpanish.Names, CurrencyNamesPortuguese.Names,
            CurrencyNamesJapanese.Names, CurrencyNamesChinese.Names,
        };
        foreach (var table in tables)
        {
            foreach (var (code, names) in table)
            {
                var parsed = CurrencyCode.Parse(code);
                foreach (string name in names)
                {
                    string key = NameKey(name);
                    Names.TryAdd(key, parsed);
                    maxWords = Math.Max(maxWords, key.Split(' ').Length);
                }
            }
        }
        MaxWords = maxWords;

        Ambiguous = new HashSet<string>(
            AmbiguousTable
                .Concat(CurrencyNamesGerman.Ambiguous)
                .Concat(CurrencyNamesSpanish.Ambiguous)
                .Concat(CurrencyNamesPortuguese.Ambiguous)
                .Concat(CurrencyNamesJapanese.Ambiguous)
                .Concat(CurrencyNamesChinese.Ambiguous)
                .Select(NameKey),
            StringComparer.Ordinal);
        WordConnectors = new HashSet<string>(WordConnectorTable.Select(NormalizeWord), StringComparer.Ordinal);
    }

    /// <summary>Single-word name keys and their code (typo tolerance, see <see cref="CurrencyTypoMatcher"/>).</summary>
    internal static IEnumerable<KeyValuePair<string, CurrencyCode>> SingleWordNames =>
        Names.Where(pair => !pair.Key.Contains(' ', StringComparison.Ordinal));

    /// <summary>Normalized ambiguous words (typo tolerance: a word close to one of them is never corrected).</summary>
    internal static IReadOnlyCollection<string> AmbiguousKeys => Ambiguous;

    /// <summary>Normalized word connectors (typo tolerance: a word close to one of them is never corrected).</summary>
    internal static IReadOnlyCollection<string> ConnectorKeys => WordConnectors;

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
        if (Names.TryGetValue(NameKey(name), out code)) return true;
        foreach (string key in SpanishPluralKeys(name))
        {
            if (Names.TryGetValue(key, out code)) return true;
        }
        return false;
    }

    /// <summary>True for a word that names several currencies ("argent", "franc", "peso"): not mapped on purpose.</summary>
    public static bool IsAmbiguous(string? name) =>
        !string.IsNullOrWhiteSpace(name)
        && (Ambiguous.Contains(NameKey(name)) || SpanishPluralKeys(name).Any(Ambiguous.Contains));

    /// <summary>
    /// Typo tolerance (one edit) on a currency code or a single-word name that is not known as typed:
    /// "uds" → USD, "gpb" → GBP, "dollr" → USD, "bitcoim" → BTC. See <see cref="CurrencyTypoMatcher"/> for the rules
    /// (codes: one swap of adjacent letters; names of 5+ letters: any single edit; unique result only).
    /// </summary>
    /// <param name="word">Typed word.</param>
    /// <param name="code">Corrected currency.</param>
    /// <param name="suggestion">What the word was read as ("USD", "dollar"), for display.</param>
    /// <returns>False for a known word, an ambiguous match, or no match.</returns>
    public static bool TryCorrectTypo(string? word, out CurrencyCode code, out string suggestion) =>
        CurrencyTypoMatcher.TryCorrect(word, out code, out suggestion);

    /// <summary>
    /// True when <paramref name="word"/> starts a known currency name (any language) that does not lead to
    /// <paramref name="code"/>, or starts an ambiguous name ("pe" → "peso", "kr" → "krone"): the word may be the start of
    /// that name rather than of <paramref name="code"/> ("ye" → "yen", not YER). Names of a currency whose code also
    /// starts with <paramref name="word"/> are ignored ("us" → "us dollar" or "usd coin": the word is the start of their
    /// codes too, USD and USDC). Case- and accent-insensitive.
    /// </summary>
    public static bool StartsNameOfOtherCurrency(string? word, CurrencyCode code)
    {
        if (string.IsNullOrWhiteSpace(word)) return false;
        string trimmed = word.Trim();
        string prefix = NormalizeWord(trimmed);

        foreach (var (key, target) in Names)
        {
            if (target == code || !key.StartsWith(prefix, StringComparison.Ordinal)) continue;
            if (target.Value.StartsWith(trimmed, StringComparison.OrdinalIgnoreCase)) continue;
            return true;
        }
        foreach (string key in Ambiguous)
        {
            if (key.StartsWith(prefix, StringComparison.Ordinal)) return true;
        }
        return false;
    }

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

    /// <summary>
    /// Other keys of a name whose words may carry a Spanish or Portuguese "-es" plural ("dólares" → "dolar",
    /// "dólares canadienses" → "dolar canadiense", "yenes" → "yen"): every combination of "-es" or "-s" removal on
    /// the words ending in "es". Empty when no word ends in "es".
    /// </summary>
    private static IEnumerable<string> SpanishPluralKeys(string name)
    {
        string[] words = name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length > MaxWords) yield break;
        for (int i = 0; i < words.Length; i++) words[i] = NormalizeWord(words[i]);

        int[] plural = Enumerable.Range(0, words.Length).Where(i => words[i].Length > 4 && words[i].EndsWith("es", StringComparison.Ordinal)).ToArray();
        if (plural.Length == 0) yield break;

        // Mask bit set: "-es" removed; clear: the usual key ("-s" removed). Mask 0 is the usual key, already tried.
        var key = new string[words.Length];
        for (int mask = 1; mask < 1 << plural.Length; mask++)
        {
            for (int i = 0; i < words.Length; i++) key[i] = WordKey(words[i]);
            for (int bit = 0; bit < plural.Length; bit++)
            {
                if ((mask & (1 << bit)) != 0) key[plural[bit]] = words[plural[bit]][..^2];
            }
            yield return string.Join(' ', key);
        }
    }

    /// <summary>Key of one normalized word: trailing plural 's' dropped on words of 4+ letters.</summary>
    private static string WordKey(string word) => word.Length > 3 && word[^1] == 's' ? word[..^1] : word;

    /// <summary>Lookup key of a name: normalized words, trailing plural 's' dropped on words of 4+ letters, single spaces.</summary>
    internal static string NameKey(string name)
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
