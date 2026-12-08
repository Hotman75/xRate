using System.Globalization;
using System.Text;
using xRate.Core.Currencies;

namespace xRate.Presentation.Palette;

/// <summary>
/// Currencies an ambiguous word may mean ("peso" → MXN, ARS…), shown as "Did you mean …?" under the
/// <see cref="PaletteErrorKind.AmbiguousCurrency"/> error. Pure, no I/O.
/// </summary>
/// <remarks>
/// Covers the words that <see cref="CurrencyAliases.IsAmbiguous"/> refuses on purpose; same normalization (case and
/// accents ignored, trailing "s" ignored on words of 4+ letters). Most used currencies first.
/// </remarks>
public static class PaletteAmbiguityCandidates
{
    private static readonly Dictionary<string, string[]> RawTable = new(StringComparer.Ordinal)
    {
        ["argent"] = ["XAG"],
        ["franc"] = ["CHF", "XOF", "XAF", "XPF"],
        ["peso"] = ["MXN", "ARS", "CLP", "COP", "PHP", "UYU"],
        ["dirham"] = ["AED", "MAD"],
        ["dinar"] = ["KWD", "BHD", "JOD", "TND", "DZD", "RSD"],
        ["couronne"] = ["SEK", "NOK", "DKK", "CZK", "ISK"],
        ["crown"] = ["SEK", "NOK", "DKK", "CZK", "ISK"],
        ["krone"] = ["NOK", "DKK"],
        ["krona"] = ["SEK", "ISK"],
        ["rial"] = ["IRR", "OMR", "YER"],
        ["riyal"] = ["SAR", "QAR"],
        // Words added with the names in German, Spanish, Portuguese, Japanese and Chinese.
        ["plata"] = ["XAG"],
        ["franco"] = ["CHF", "XOF", "XAF", "XPF"],
        ["corona"] = ["SEK", "NOK", "DKK", "CZK", "ISK"],
        ["coroa"] = ["SEK", "NOK", "DKK", "CZK", "ISK"],
        ["kronen"] = ["SEK", "NOK", "DKK", "CZK", "ISK"],
        ["ペソ"] = ["MXN", "ARS", "CLP", "COP", "PHP", "UYU"],
        ["フラン"] = ["CHF", "XOF", "XAF", "XPF"],
        ["クローナ"] = ["SEK", "ISK"],
        ["クローネ"] = ["NOK", "DKK"],
        ["ディナール"] = ["KWD", "BHD", "JOD", "TND", "DZD", "RSD"],
        ["ディルハム"] = ["AED", "MAD"],
        ["リヤル"] = ["SAR", "QAR"],
        ["リアル"] = ["IRR", "OMR", "YER"],
        ["比索"] = ["MXN", "ARS", "CLP", "COP", "PHP", "UYU"],
        ["法郎"] = ["CHF", "XOF", "XAF", "XPF"],
        ["克朗"] = ["SEK", "NOK", "DKK", "CZK", "ISK"],
        ["第纳尔"] = ["KWD", "BHD", "JOD", "TND", "DZD", "RSD"],
        ["迪拉姆"] = ["AED", "MAD"],
        ["里亚尔"] = ["IRR", "OMR", "YER", "SAR", "QAR"],
    };

    /// <summary><see cref="RawTable"/> with keys normalized by <see cref="Key"/> (kana voicing marks included).</summary>
    private static readonly Dictionary<string, string[]> Table =
        RawTable.ToDictionary(pair => Key(pair.Key), pair => pair.Value, StringComparer.Ordinal);

    /// <summary>Candidates of <paramref name="word"/>; empty when the word is not ambiguous or unknown here.</summary>
    public static IReadOnlyList<CurrencyCode> For(string? word)
    {
        if (string.IsNullOrWhiteSpace(word) || !CurrencyAliases.IsAmbiguous(word)) return [];
        if (!Table.TryGetValue(Key(word), out string[]? codes)) return [];

        var result = new List<CurrencyCode>(codes.Length);
        foreach (string code in codes) result.Add(CurrencyCode.Parse(code));
        return result;
    }

    /// <summary>Candidates joined for <see cref="IPaletteTexts.DidYouMean"/> ("MXN, ARS, CLP").</summary>
    public static string Join(IReadOnlyList<CurrencyCode> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        return string.Join(", ", candidates.Select(c => c.Value));
    }

    /// <summary>Lower case, no accent, trailing "s" removed on words of 4+ letters.</summary>
    private static string Key(string word)
    {
        string decomposed = word.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (char c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) builder.Append(c);
        }

        string key = builder.ToString();
        return key.Length >= 4 && key[^1] == 's' ? key[..^1] : key;
    }
}
