using xRate.Core.Currencies;
using xRate.Core.Parsing;

namespace xRate.Presentation.Palette.Search;

/// <summary>
/// Search box suggestion of the palette rows (<see cref="PaletteRow.TextToSuggest"/>): completion of a currency code
/// only. Pure, no I/O.
/// <list type="bullet">
/// <item>The last word of the query, when it is made of letters only and is a strict prefix of a currency code, is
/// completed with that code: favorites first (in their order), then the catalog ("100 us" → "100 usd").
/// The typed text is kept as is; the added letters follow the case of the last typed letter ("100 US" → "100 USD").</item>
/// <item>Nothing when the query ends with a space, the word is shorter than 2 letters, is already a code or a currency
/// name, starts a word of the parser (connector "to", "en", "vers"…, date word "on", "au", "as of", "yesterday", month
/// name "mar", "nov"…, <see cref="QueryReservedWords"/>), or starts a currency name leading to another currency
/// ("ye" → "yen", "do" → "dollar", "pe" → "peso", <see cref="CurrencyAliases.StartsNameOfOtherCurrency"/>).</item>
/// </list>
/// Codes only: currency names are never completed. Rows whose primary action replaces the query (home examples) get
/// no suggestion: Enter already puts their query in the search box. Not used on the catalog page.
/// </summary>
public static class QueryCompletion
{
    /// <summary>Shortest word completed (a single letter is too vague, "100k" would read as "100kes").</summary>
    public const int MinWordLength = 2;

    /// <summary>
    /// <paramref name="query"/> with its last word completed to a currency code, or null when there is nothing to
    /// complete (see <see cref="QueryCompletion"/>).
    /// </summary>
    /// <param name="query">Search text as typed.</param>
    /// <param name="favorites">Favorites, tried first in their order.</param>
    /// <param name="catalog">Known currencies, tried after the favorites in their order.</param>
    public static string? Suggest(string? query, IReadOnlyList<CurrencyCode> favorites, IReadOnlyList<CurrencyInfo> catalog)
    {
        ArgumentNullException.ThrowIfNull(favorites);
        ArgumentNullException.ThrowIfNull(catalog);
        if (string.IsNullOrEmpty(query)) return null;

        int start = query.Length;
        while (start > 0 && char.IsAsciiLetter(query[start - 1])) start--;
        int length = query.Length - start;
        if (length < MinWordLength || length >= CurrencyCode.MaxLength) return null;

        string word = query[start..];
        if (IsReserved(word) || IsKnown(word, favorites, catalog)) return null;

        CurrencyCode? match = FirstStartingWith(word, favorites) ?? FirstStartingWith(word, catalog.Select(c => c.Code));
        if (match is not { } code) return null;
        if (CurrencyAliases.StartsNameOfOtherCurrency(word, code)) return null;

        string rest = code.Value[length..];
        return query + (char.IsUpper(query[^1]) ? rest.ToUpperInvariant() : rest.ToLowerInvariant());
    }

    /// <summary>
    /// <paramref name="rows"/> with <see cref="Suggest"/> as their <see cref="PaletteRow.TextToSuggest"/> (same text on
    /// every row, computed once). Rows left as is when there is nothing to suggest, when they already carry a suggestion,
    /// or when their primary action replaces the query.
    /// </summary>
    public static IReadOnlyList<PaletteRow> Apply(
        IReadOnlyList<PaletteRow> rows, string? query, IReadOnlyList<CurrencyCode> favorites, IReadOnlyList<CurrencyInfo> catalog)
    {
        ArgumentNullException.ThrowIfNull(rows);
        string? suggestion = Suggest(query, favorites, catalog);
        if (suggestion is null) return rows;

        var result = new List<PaletteRow>(rows.Count);
        foreach (PaletteRow row in rows)
        {
            bool keep = row.TextToSuggest is not null || row.Primary.Kind == PaletteActionKind.ReplaceQuery;
            result.Add(keep ? row : row with { TextToSuggest = suggestion });
        }
        return result;
    }

    private static bool IsReserved(string word) =>
        CurrencyAliases.IsConnector(word) || QueryReservedWords.StartsReservedWord(word);

    /// <summary>The word already names a currency: a code of the lists, or a name ("yen").</summary>
    private static bool IsKnown(string word, IReadOnlyList<CurrencyCode> favorites, IReadOnlyList<CurrencyInfo> catalog)
    {
        if (CurrencyAliases.TryGetCode(word, out _)) return true;
        if (!CurrencyCode.TryParse(word, out CurrencyCode code)) return false;
        return favorites.Contains(code) || catalog.Any(c => c.Code == code);
    }

    private static CurrencyCode? FirstStartingWith(string word, IEnumerable<CurrencyCode> codes)
    {
        foreach (CurrencyCode code in codes)
        {
            if (!code.IsEmpty && code.Value.Length > word.Length && code.Value.StartsWith(word, StringComparison.OrdinalIgnoreCase))
            {
                return code;
            }
        }
        return null;
    }
}
