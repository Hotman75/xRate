using System.Globalization;
using xRate.Core.Currencies;
using xRate.Core.Services;

namespace xRate.Core.Parsing;

/// <summary>
/// Turns the words of a lexed query into currencies or connectors. For each run of consecutive words,
/// in this order:
/// <list type="number">
/// <item>multi-word names, longest first ("livres sterling", "dollar de hong kong");</item>
/// <item>word connectors ("to", "en", "nach");</item>
/// <item>codes of 3 to 5 letters (<see cref="CurrencyService.IsValidCurrencyCode"/>: "usd", "usdt");</item>
/// <item>single-word names ("dollars", "yens", "bitcoin");</item>
/// <item>glued pairs of 3-letter codes, historical format ("usdeur");</item>
/// <item>letter symbols ("kr", "zł", "Ξ").</item>
/// </list>
/// Codes come before names so that a typed code always wins.
/// </summary>
/// <remarks>
/// A word that none of these steps knows (and that is not an ambiguous currency word) is then tried, in this order,
/// as a magnitude or a sub-unit (<see cref="QueryMagnitudeResolver"/>: "5k", "100万円", "100 sats"), then as a typo
/// (<see cref="CurrencyAliases.TryCorrectTypo"/>: "uds" → USD, reported in the corrections). These fallbacks only
/// run where the query would otherwise fail with <see cref="QueryParseStatus.UnknownCurrency"/>.
/// </remarks>
internal static class QueryCurrencyResolver
{
    /// <summary>Resolution with the invariant culture for magnitude words, corrections not reported.</summary>
    public static QueryParseStatus Resolve(List<QueryToken> tokens, List<QueryToken> resolved, out string? detail) =>
        Resolve(tokens, resolved, CultureInfo.InvariantCulture, null, out detail);

    /// <param name="tokens">Lexed tokens.</param>
    /// <param name="resolved">Receives the resolved tokens.</param>
    /// <param name="culture">Culture of the query (magnitude words such as "billion" or "mil").</param>
    /// <param name="corrections">Receives the typo corrections; null to ignore them.</param>
    /// <param name="detail">Offending word on failure.</param>
    public static QueryParseStatus Resolve(
        List<QueryToken> tokens, List<QueryToken> resolved, CultureInfo culture, List<QueryCorrection>? corrections, out string? detail)
    {
        detail = null;
        int i = 0;
        while (i < tokens.Count)
        {
            if (tokens[i].Kind != QueryTokenKind.Word)
            {
                resolved.Add(tokens[i]);
                i++;
                continue;
            }

            int consumed = TryResolveMultiWord(tokens, i, resolved);
            if (consumed > 0)
            {
                i += consumed;
                continue;
            }

            QueryParseStatus status = ResolveWord(tokens[i].Text, resolved);
            if (status == QueryParseStatus.UnknownCurrency)
            {
                status = ResolveUnknown(tokens, i, culture, resolved, corrections);
            }
            if (status != QueryParseStatus.Success)
            {
                detail = tokens[i].Text;
                return status;
            }
            i++;
        }
        return QueryParseStatus.Success;
    }

    /// <summary>
    /// A single currency for <paramref name="word"/>: code, single-word name or letter symbol ("usd", "円", "kr").
    /// Connectors, ambiguous words and glued code pairs are not currencies here.
    /// </summary>
    public static bool TryResolveCurrency(string word, out CurrencyCode code)
    {
        code = default;
        if (string.IsNullOrWhiteSpace(word) || CurrencyAliases.IsConnector(word)) return false;
        if (CurrencyService.IsValidCurrencyCode(word))
        {
            code = CurrencyCode.Parse(word);
            return true;
        }
        return CurrencyAliases.TryGetCode(word, out code) || CurrencyAliases.TryGetSymbol(word, out code);
    }

    /// <summary>
    /// True when a currency starts at <paramref name="index"/> of the lexed tokens, without resolving anything: a
    /// symbol already lexed as a currency, or a word that is a code, name, letter symbol, sub-unit ("sats"), glued
    /// pair of codes or the first word of a multi-word name. Typos do not count.
    /// </summary>
    public static bool StartsCurrencyAt(List<QueryToken> tokens, int index)
    {
        QueryToken token = tokens[index];
        if (token.Kind == QueryTokenKind.Currency) return true;
        if (token.Kind != QueryTokenKind.Word) return false;

        string word = token.Text;
        if (TryResolveCurrency(word, out _) || SubunitAliases.TryGet(word, out _, out _)) return true;
        if (word.Length == 2 * CurrencyCode.MinLength
            && CurrencyService.IsValidCurrencyCode(word[..3])
            && CurrencyService.IsValidCurrencyCode(word[3..]))
        {
            return true;
        }
        return TryResolveMultiWord(tokens, index, new List<QueryToken>()) > 0;
    }

    /// <summary>Fallbacks for an unknown word: magnitude or sub-unit, then typo correction.</summary>
    private static QueryParseStatus ResolveUnknown(
        List<QueryToken> tokens, int index, CultureInfo culture, List<QueryToken> resolved, List<QueryCorrection>? corrections)
    {
        if (QueryMagnitudeResolver.TryResolve(tokens, index, culture, resolved)) return QueryParseStatus.Success;

        string word = tokens[index].Text;
        if (!CurrencyAliases.TryCorrectTypo(word, out CurrencyCode corrected, out string suggestion))
        {
            return QueryParseStatus.UnknownCurrency;
        }
        resolved.Add(QueryToken.CurrencyOf(corrected, word));
        corrections?.Add(new QueryCorrection(word, suggestion, corrected));
        return QueryParseStatus.Success;
    }

    /// <summary>Longest multi-word name starting at <paramref name="start"/>; number of words consumed (0 = none).</summary>
    private static int TryResolveMultiWord(List<QueryToken> tokens, int start, List<QueryToken> resolved)
    {
        int available = 0;
        while (start + available < tokens.Count && available < CurrencyAliases.MaxWords
               && tokens[start + available].Kind == QueryTokenKind.Word)
        {
            available++;
        }

        for (int count = available; count >= 2; count--)
        {
            string name = string.Join(' ', tokens.Skip(start).Take(count).Select(t => t.Text));
            if (CurrencyAliases.TryGetCode(name, out CurrencyCode code))
            {
                resolved.Add(QueryToken.CurrencyOf(code, name));
                return count;
            }
        }
        return 0;
    }

    private static QueryParseStatus ResolveWord(string word, List<QueryToken> resolved)
    {
        if (CurrencyAliases.IsConnector(word))
        {
            resolved.Add(QueryToken.Connector(word));
            return QueryParseStatus.Success;
        }

        if (CurrencyService.IsValidCurrencyCode(word))
        {
            resolved.Add(QueryToken.CurrencyOf(CurrencyCode.Parse(word), word));
            return QueryParseStatus.Success;
        }

        if (CurrencyAliases.TryGetCode(word, out CurrencyCode named))
        {
            resolved.Add(QueryToken.CurrencyOf(named, word));
            return QueryParseStatus.Success;
        }

        if (word.Length == 2 * CurrencyCode.MinLength
            && CurrencyService.IsValidCurrencyCode(word[..3])
            && CurrencyService.IsValidCurrencyCode(word[3..]))
        {
            resolved.Add(QueryToken.CurrencyOf(CurrencyCode.Parse(word[..3]), word[..3]));
            resolved.Add(QueryToken.CurrencyOf(CurrencyCode.Parse(word[3..]), word[3..]));
            return QueryParseStatus.Success;
        }

        if (CurrencyAliases.TryGetSymbol(word, out CurrencyCode symbol))
        {
            resolved.Add(QueryToken.CurrencyOf(symbol, word));
            return QueryParseStatus.Success;
        }

        return CurrencyAliases.IsAmbiguous(word) ? QueryParseStatus.AmbiguousCurrency : QueryParseStatus.UnknownCurrency;
    }
}
