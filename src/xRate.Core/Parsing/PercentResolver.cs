namespace xRate.Core.Parsing;

/// <summary>
/// Resolves percentages before evaluation, with the exact semantics of the historical
/// DataTable-based evaluator (two textual rewrites, applied in this order):
/// <list type="number">
/// <item><c>A ± B%</c>, where A and B are typed numbers: B% becomes <c>A × B / 100</c>,
/// A being the number written just before the operator ("100 + 10%" = 110, "2*10 + 5%" = 20.5).</item>
/// <item>Any remaining <c>B%</c>: <c>B / 100</c> ("50%" = 0.5, "200 * 10%" = 20).</item>
/// </list>
/// A '%' that follows anything else (")", a computed value, another '%') is left as is
/// and the evaluator reports a syntax error.
/// </summary>
internal static class PercentResolver
{
    public static void Resolve(List<ExpressionToken> tokens)
    {
        ResolveRelativeToPrecedingNumber(tokens);
        ResolveStandalone(tokens);
    }

    /// <summary>Rule 1: scan left to right, non-overlapping (like Regex.Replace).</summary>
    private static void ResolveRelativeToPrecedingNumber(List<ExpressionToken> tokens)
    {
        int i = 0;
        while (i + 3 < tokens.Count)
        {
            if (tokens[i].IsLiteralNumber
                && tokens[i + 1].IsAdditive
                && tokens[i + 2].IsLiteralNumber
                && tokens[i + 3].Kind == ExpressionTokenKind.Percent)
            {
                decimal a = tokens[i].Value;
                decimal b = tokens[i + 2].Value;
                tokens[i + 2] = ExpressionToken.Computed(a * b / 100);
                tokens.RemoveAt(i + 3);
                i += 3; // resume right after the consumed '%'
                continue;
            }
            i++;
        }
    }

    /// <summary>Rule 2: a typed number followed by '%'.</summary>
    private static void ResolveStandalone(List<ExpressionToken> tokens)
    {
        for (int i = 0; i + 1 < tokens.Count; i++)
        {
            if (tokens[i].IsLiteralNumber && tokens[i + 1].Kind == ExpressionTokenKind.Percent)
            {
                tokens[i] = ExpressionToken.Computed(tokens[i].Value / 100);
                tokens.RemoveAt(i + 1);
            }
        }
    }
}
