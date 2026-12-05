using xRate.Core.Currencies;

namespace xRate.Presentation.Palette.Search;

/// <summary>
/// Search box suggestion of the palette rows (<see cref="PaletteRow.TextToSuggest"/>). Pure, no I/O.
/// <list type="bullet">
/// <item>A row whose primary action replaces the query (example rows) suggests that query.</item>
/// <item>Otherwise the last word of the query, when it is made of letters only and is a strict prefix of a currency
/// code, is completed with that code: favorites first (in their order), then the catalog ("100 us" → "100 usd").
/// The typed text is kept as is; the added letters follow the case of the last typed letter ("100 US" → "100 USD").</item>
/// <item>Nothing when the query ends with a space, the word is shorter than 2 letters, is already a code or a currency
/// name, or is a connector ("to", "en", "au"…): those words are not the start of a currency.</item>
/// </list>
/// Codes only: currency names are never completed. Not used on the catalog page.
/// </summary>
public static class QueryCompletion
{
    /// <summary>Shortest word completed (a single letter is too vague, "100k" would read as "100kes").</summary>
    public const int MinWordLength = 2;

    /// <summary>
    /// Date clause connectors of the parser (<c>QueryDateParser</c>: "on", "at", "le", "au", "du", "as of"); "au"
    /// would otherwise read as the start of AUD in "100 usd to eur au 01/03/2024".
    /// </summary>
    private static readonly string[] DateWords = ["on", "at", "le", "au", "du", "as", "of"];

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

        string rest = code.Value[length..];
        return query + (char.IsUpper(query[^1]) ? rest.ToUpperInvariant() : rest.ToLowerInvariant());
    }

    /// <summary>
    /// <paramref name="rows"/> with their <see cref="PaletteRow.TextToSuggest"/> filled when not already set: the query of
    /// a <see cref="PaletteActionKind.ReplaceQuery"/> primary action, otherwise <see cref="Suggest"/> (same text on
    /// every row, computed once); rows left as is when there is nothing to suggest.
    /// </summary>
    public static IReadOnlyList<PaletteRow> Apply(
        IReadOnlyList<PaletteRow> rows, string? query, IReadOnlyList<CurrencyCode> favorites, IReadOnlyList<CurrencyInfo> catalog)
    {
        ArgumentNullException.ThrowIfNull(rows);
        string? suggestion = Suggest(query, favorites, catalog);

        var result = new List<PaletteRow>(rows.Count);
        foreach (PaletteRow row in rows)
        {
            string? text = row.TextToSuggest
                ?? (row.Primary is { Kind: PaletteActionKind.ReplaceQuery, Text: { Length: > 0 } replaced } ? replaced : suggestion);
            result.Add(text is null || ReferenceEquals(text, row.TextToSuggest) ? row : row with { TextToSuggest = text });
        }
        return result;
    }

    private static bool IsReserved(string word) =>
        CurrencyAliases.IsConnector(word) || DateWords.Contains(word, StringComparer.OrdinalIgnoreCase);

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
