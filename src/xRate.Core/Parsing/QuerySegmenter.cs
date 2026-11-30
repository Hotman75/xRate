namespace xRate.Core.Parsing;

/// <summary>
/// Splits the body of a query (target removed) into terms, one currency per term.
/// </summary>
/// <remarks>
/// <para>The body is first cut at every binary '+' or '-' outside parentheses. A piece without currency
/// is then glued to the next piece carrying a currency (or to the previous one when none follows), so that a '+'
/// splits terms only when both sides carry their own currency:</para>
/// <code>
/// "100 usd + 50 eur"  → [100 usd] [+ 50 eur]
/// "10+5% usd"         → [10 + 5% usd]        ("10" glued to the next piece)
/// "$10 + 5%"          → [$ 10 + 5%]          ("+ 5%" glued to the previous piece)
/// "100 usd + 5% + 20 eur" → [100 usd + 5%] [+ 20 eur]  (a lone "+ 5%" applies to what precedes)
/// "2*(3+4) eur"       → [2 * (3 + 4) eur]    ('+' inside parentheses)
/// </code>
/// Every piece after the first starts with its additive operator (the sign of the term).
/// </remarks>
internal static class QuerySegmenter
{
    public static List<List<QueryToken>> Split(IReadOnlyList<QueryToken> body)
    {
        var pieces = new List<List<QueryToken>> { new() };
        int depth = 0;
        for (int k = 0; k < body.Count; k++)
        {
            QueryToken token = body[k];
            if (token is { Kind: QueryTokenKind.Operator, Operator: '(' }) depth++;
            else if (token is { Kind: QueryTokenKind.Operator, Operator: ')' }) depth = Math.Max(0, depth - 1);

            bool splits = token.IsAdditive && depth == 0 && k > 0 && body[k - 1].EndsOperand && pieces[^1].Count > 0;
            if (splits) pieces.Add(new List<QueryToken>());
            pieces[^1].Add(token);
        }
        return Merge(pieces);
    }

    private static List<List<QueryToken>> Merge(List<List<QueryToken>> pieces)
    {
        var merged = new List<List<QueryToken>>();
        var pending = new List<QueryToken>();
        for (int i = 0; i < pieces.Count; i++)
        {
            List<QueryToken> piece = pieces[i];
            if (!HasCurrency(piece))
            {
                // Glue forward when a later piece carries a currency ("- 10+5% eur" stays one term),
                // backward only for a trailing currency-less piece ("$10 + 5%").
                // A lone percent increment ("+ 5%") applies to what precedes: glued backward when no
                // currency-less piece is pending ("100 usd + 5% + 20 eur" → [100 usd + 5%] [+ 20 eur]).
                bool laterCurrency = pieces.Skip(i + 1).Any(HasCurrency);
                bool gluesBackward = !laterCurrency || (pending.Count == 0 && IsPercentIncrement(piece));
                if (merged.Count > 0 && gluesBackward) merged[^1].AddRange(piece);
                else pending.AddRange(piece);
                continue;
            }

            if (pending.Count > 0)
            {
                pending.AddRange(piece);
                merged.Add(pending);
                pending = new List<QueryToken>();
            }
            else
            {
                merged.Add(piece);
            }
        }

        if (merged.Count == 0) merged.Add(pending);
        return merged;
    }

    /// <summary>True for a piece made of a sign, a number and '%' only ("+ 5%").</summary>
    private static bool IsPercentIncrement(List<QueryToken> piece) =>
        piece.Count == 3
        && piece[0].IsAdditive
        && piece[1].Kind == QueryTokenKind.Number
        && piece[2] is { Kind: QueryTokenKind.Operator, Operator: '%' };

    private static bool HasCurrency(List<QueryToken> piece) => piece.Any(t => t.Kind == QueryTokenKind.Currency);
}
