using System.Globalization;
using xRate.Core.Currencies;

namespace xRate.Core.Parsing;

/// <summary>
/// Final date clause of a query, phase 7b (docs/v2/PHASE7B.md §2.2): "<c>&lt;connector&gt; &lt;date&gt;</c>",
/// connectors <c>on</c>, <c>at</c>, <c>as of</c>, <c>@</c>, <c>le</c>, <c>au</c>, <c>du</c>; dates ISO, numeric in the
/// culture, "March 1, 2024", "1 Mar 2024", "le 1er mars 2024", "yesterday" / "hier" (see <see cref="QueryDateReader"/>).
/// The clause is removed only when the rest after the connector is entirely a date (additive extraction).
/// No reflection (trim/AOT safe).
/// </summary>
/// <remarks>
/// Only the last connector of the text can start the clause: a date never contains a connector, so an earlier one
/// would leave a non-date word after it. Something must precede the connector ("on 2024-03-01" alone is left as is).
/// </remarks>
public static class QueryDateParser
{
    /// <summary>First date with rates (Frankfurter: ECB reference rates from Jan 4, 1999).</summary>
    public static readonly DateOnly MinDate = new(1999, 1, 4);

    /// <summary>Connectors written as whole words (compared case- and accent-insensitively). "as of" is handled apart.</summary>
    private static readonly string[] WordConnectors = ["on", "at", "le", "au", "du"];

    /// <summary>
    /// Reads and removes the final date clause of <paramref name="text"/>.
    /// Today gives <see cref="QueryDateResult.AsOf"/> = null (current rates); after <paramref name="today"/>:
    /// <see cref="QueryParseStatus.DateInFuture"/>; before <see cref="MinDate"/>: <see cref="QueryParseStatus.DateTooOld"/>.
    /// </summary>
    /// <param name="text">Query text.</param>
    /// <param name="culture">Culture of the numeric dates ("01/03/2024" is March 1 in fr-FR).</param>
    /// <param name="today">Today's date (injected for tests).</param>
    public static QueryDateResult Extract(string text, CultureInfo culture, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(culture);

        if (!TryFindLastConnector(text, out int start, out int restStart)) return QueryDateResult.NoDate(text);

        string prefix = text[..start].TrimEnd();
        if (prefix.Length == 0) return QueryDateResult.NoDate(text);

        string clause = text[restStart..].Trim();
        switch (QueryDateReader.Read(clause, culture, today, out DateOnly date))
        {
            case QueryDateReadOutcome.NotDate:
                return QueryDateResult.NoDate(text);
            case QueryDateReadOutcome.Invalid:
                return QueryDateResult.Failure(QueryParseStatus.InvalidDate, prefix, clause);
        }

        if (date > today) return QueryDateResult.Failure(QueryParseStatus.DateInFuture, prefix, clause);
        if (date < MinDate) return QueryDateResult.Failure(QueryParseStatus.DateTooOld, prefix, clause);
        return new QueryDateResult(QueryParseStatus.Success, prefix, date == today ? null : date);
    }

    /// <summary>
    /// Last connector of <paramref name="text"/>: start of the connector and start of the text after it.
    /// "@" may be glued ("100 usd@2024-03-01"); the other connectors are whole words.
    /// </summary>
    private static bool TryFindLastConnector(string text, out int start, out int restStart)
    {
        start = -1;
        restStart = -1;

        int at = text.LastIndexOf('@');
        if (at >= 0)
        {
            start = at;
            restStart = at + 1;
        }

        int previousStart = -1;
        string? previousWord = null;
        int i = 0;
        while (i < text.Length)
        {
            if (char.IsWhiteSpace(text[i]))
            {
                i++;
                continue;
            }

            int wordStart = i;
            while (i < text.Length && !char.IsWhiteSpace(text[i])) i++;
            string word = CurrencyAliases.NormalizeWord(text[wordStart..i]);

            int candidate = -1;
            if (Array.IndexOf(WordConnectors, word) >= 0) candidate = wordStart;
            else if (word == "of" && previousWord == "as") candidate = previousStart;

            if (candidate > start)
            {
                start = candidate;
                restStart = i;
            }

            previousStart = wordStart;
            previousWord = word;
        }

        return start >= 0;
    }
}
