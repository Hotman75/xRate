using System.Globalization;
using xRate.Core.Helpers;

namespace xRate.Core.Parsing;

/// <summary>
/// Leading percentage of the rest of the query: "15% of 200 eur in usd" (or "15% 200 eur in usd") = 30 eur in usd.
/// </summary>
/// <remarks>
/// <para>Recognized only at the very start of the query: a typed number, '%', then "of" (en), "de" (fr, es, pt-BR)
/// or "von" (de), or directly the next operand: a number ("15% 200 eur", "15%200eur"), a prefix currency followed by a
/// number ("15% $200", "15% USD 200") or an opening parenthesis ("15% (100+50) eur"). These tokens are removed before the words are resolved, and every term built from the rest
/// is scaled by the percentage (distributive: "10% of 100 usd + 50 eur" = 10 usd + 5 eur).</para>
/// <para>Increments and discounts ("49.99 usd +20%", "200 eur -15%") need nothing here: a lone "± N%" after an
/// amount is glued to it by <see cref="QuerySegmenter"/> and resolved by <see cref="PercentResolver"/>.</para>
/// </remarks>
internal static class QueryPercentOf
{
    private static readonly HashSet<string> OfWords = new(StringComparer.OrdinalIgnoreCase) { "of", "de", "von" };

    /// <summary>
    /// Removes a leading "N% of" from <paramref name="lexed"/>; <paramref name="factor"/> is N / 100, or null when
    /// the query does not start with it (tokens unchanged).
    /// </summary>
    public static QueryParseStatus TryExtract(List<QueryToken> lexed, CultureInfo culture, out double? factor, out string? detail)
    {
        factor = null;
        detail = null;
        if (lexed.Count < 3
            || lexed[0].Kind != QueryTokenKind.Number
            || lexed[1] is not { Kind: QueryTokenKind.Operator, Operator: '%' })
        {
            return QueryParseStatus.Success;
        }

        // "15% of 200 eur" removes three tokens; "15% 200 eur", "15%200eur", "15% $200", "15% USD 200" and
        // "15% (100+50) eur" (an operand right after) only two.
        int removed;
        if (lexed[2].Kind == QueryTokenKind.Word && OfWords.Contains(lexed[2].Text)) removed = 3;
        else if (StartsOperand(lexed, 2)) removed = 2;
        else return QueryParseStatus.Success;

        EvaluationResult percent = ExpressionEvaluator.Evaluate(lexed[0].Text, culture);
        if (!percent.IsSuccess)
        {
            detail = lexed[0].Text;
            return percent.Status == EvaluationStatus.NotFinite ? QueryParseStatus.NotFinite : QueryParseStatus.InvalidNumber;
        }

        if (lexed.Count == removed)
        {
            detail = lexed[2].Text;
            return QueryParseStatus.SyntaxError; // "15% of": nothing to take the percentage of
        }

        factor = percent.Value / 100;
        lexed.RemoveRange(0, removed);
        return QueryParseStatus.Success;
    }

    /// <summary>
    /// True when an amount starts at <paramref name="index"/>: a number, an opening parenthesis, or a prefix currency
    /// (symbol or code/name) immediately followed by a number ("$200", "USD 200").
    /// </summary>
    private static bool StartsOperand(List<QueryToken> lexed, int index)
    {
        QueryToken token = lexed[index];
        if (token.Kind == QueryTokenKind.Number) return true;
        if (token is { Kind: QueryTokenKind.Operator, Operator: '(' }) return true;
        if (index + 1 >= lexed.Count || lexed[index + 1].Kind != QueryTokenKind.Number) return false;
        return token.Kind == QueryTokenKind.Currency
            || (token.Kind == QueryTokenKind.Word && QueryCurrencyResolver.TryResolveCurrency(token.Text, out _));
    }

    /// <summary>Scales every term by <paramref name="factor"/>; fails when an amount leaves <see cref="AmountLimits"/>.</summary>
    public static QueryParseStatus Apply(List<ConversionTerm> terms, double factor)
    {
        for (int k = 0; k < terms.Count; k++)
        {
            double amount = terms[k].Amount * factor;
            if (!double.IsFinite(amount)) return QueryParseStatus.NotFinite;
            if (!AmountLimits.IsWithinLimit(amount)) return QueryParseStatus.AmountTooLarge;
            terms[k] = terms[k] with { Amount = amount };
        }
        return QueryParseStatus.Success;
    }
}
