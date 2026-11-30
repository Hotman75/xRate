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
internal static class QueryCurrencyResolver
{
    public static QueryParseStatus Resolve(List<QueryToken> tokens, List<QueryToken> resolved, out string? detail)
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
            if (status != QueryParseStatus.Success)
            {
                detail = tokens[i].Text;
                return status;
            }
            i++;
        }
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
