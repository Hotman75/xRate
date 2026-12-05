using xRate.Core.Currencies;

namespace xRate.Core.Parsing;

/// <summary>
/// Targets after the connector: one currency or a list ("to eur", "to eur, gbp, jpy", "in eur gbp", "→ eur/gbp").
/// </summary>
/// <remarks>
/// <para>Separators between targets: spaces, list separators (',' ';' and their fullwidth or CJK forms) and '/'.
/// A list exists only after the connector, so "1,5 usd to eur, gbp" stays safe in a comma-decimal culture: the
/// ',' of "1,5" is followed by a digit and read as part of the number by the lexer.</para>
/// <para>A trailing separator is tolerated ("to eur," while typing); a leading or doubled one is a syntax error.
/// Duplicates are dropped; more than <see cref="ConversionQuery.MaxTargets"/> distinct targets is a syntax error.</para>
/// </remarks>
internal static class QueryTargetList
{
    /// <summary>True for a list separator character (',' ';' and their fullwidth or CJK forms).</summary>
    public static bool IsListSeparator(char c) => c is ',' or ';' or '，' or '；' or '、';

    /// <summary>
    /// A list separator before the connector (or without connector) is a syntax error, reported on the lexed tokens
    /// before any word is resolved: the same status and detail as before list separators existed.
    /// </summary>
    public static QueryParseStatus CheckSeparators(List<QueryToken> lexed, out string? detail)
    {
        detail = null;
        foreach (QueryToken token in lexed)
        {
            if (token.Kind == QueryTokenKind.Connector) return QueryParseStatus.Success;
            if (token.Kind == QueryTokenKind.Word && CurrencyAliases.IsConnector(token.Text)) return QueryParseStatus.Success;
            if (token.Kind == QueryTokenKind.Separator)
            {
                detail = token.Text;
                return QueryParseStatus.SyntaxError;
            }
        }
        return QueryParseStatus.Success;
    }

    /// <summary>Reads the targets in <paramref name="tokens"/> (resolved tokens after the connector, at least one).</summary>
    public static QueryParseStatus TryRead(List<QueryToken> tokens, out List<CurrencyCode> targets, out string? detail)
    {
        targets = new List<CurrencyCode>(1);
        detail = null;

        bool expectsCurrency = true;
        foreach (QueryToken token in tokens)
        {
            if (token.Kind == QueryTokenKind.Currency)
            {
                if (!targets.Contains(token.Currency))
                {
                    if (targets.Count == ConversionQuery.MaxTargets)
                    {
                        detail = token.Text;
                        return QueryParseStatus.SyntaxError;
                    }
                    targets.Add(token.Currency);
                }
                expectsCurrency = false;
                continue;
            }

            if (IsSeparator(token) && !expectsCurrency)
            {
                expectsCurrency = true;
                continue;
            }

            detail = token.Text;
            return QueryParseStatus.SyntaxError;
        }

        return targets.Count > 0 ? QueryParseStatus.Success : QueryParseStatus.SyntaxError;
    }

    private static bool IsSeparator(QueryToken token) =>
        token.Kind == QueryTokenKind.Separator || token is { Kind: QueryTokenKind.Operator, Operator: '/' };
}
