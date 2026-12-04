using System.Globalization;
using xRate.Core.Currencies;
using xRate.Core.Helpers;

namespace xRate.Core.Parsing;

/// <summary>
/// Builds a <see cref="ConversionTerm"/> from a segment produced by <see cref="QuerySegmenter"/>:
/// the currency is taken out, the remaining tokens form an expression evaluated by <see cref="ExpressionEvaluator"/>.
/// </summary>
internal static class QueryTermBuilder
{
    /// <param name="segment">Tokens of the term (at most one currency expected).</param>
    /// <param name="hasSign">True for a term after the first one: its first token is its '+' or '-' sign.</param>
    /// <param name="allowImplicitOne">True when a currency without amount means 1 ("btc", "usd eur").</param>
    /// <param name="culture">Culture used to read numbers.</param>
    public static QueryParseStatus TryBuild(
        List<QueryToken> segment,
        bool hasSign,
        bool allowImplicitOne,
        CultureInfo culture,
        out ConversionTerm? term,
        out string? detail)
    {
        term = null;
        detail = null;

        CurrencyCode? currency = null;
        var expression = new List<QueryToken>(segment.Count);
        foreach (QueryToken token in segment)
        {
            if (token.Kind != QueryTokenKind.Currency)
            {
                expression.Add(token);
                continue;
            }
            if (currency is not null)
            {
                detail = token.Text;
                return QueryParseStatus.SyntaxError;
            }
            currency = token.Currency;
        }

        bool negative = false;
        if (hasSign && expression.Count > 0 && expression[0].IsAdditive)
        {
            negative = expression[0].Operator == '-';
            expression.RemoveAt(0);
        }

        if (expression.Count == 0)
        {
            if (!allowImplicitOne || currency is null) return QueryParseStatus.SyntaxError;
            term = new ConversionTerm(1, currency);
            return QueryParseStatus.Success;
        }

        for (int k = 1; k < expression.Count; k++)
        {
            if (expression[k].Kind == QueryTokenKind.Number && expression[k - 1].Kind == QueryTokenKind.Number)
            {
                detail = expression[k].Text;
                return QueryParseStatus.SyntaxError; // "100 usd 50": two amounts for one term
            }
        }

        string text = negative ? NegatedText(expression) : Join(expression);

        EvaluationResult result = ExpressionEvaluator.Evaluate(text, culture);
        if (!result.IsSuccess) return Map(result.Status);
        if (!AmountLimits.IsWithinLimit(result.Value)) return QueryParseStatus.AmountTooLarge;

        term = new ConversionTerm(result.Value, currency);
        return QueryParseStatus.Success;
    }

    /// <summary>
    /// Text of a term whose sign is '-': the sign is a unary minus applied to the leading operand only
    /// ("- 10 + 5" = -10 + 5), together with the percent increments that follow it, since a percentage
    /// applies to what precedes ("- 10 + 5%" = -(10 + 5%) = -10.5).
    /// </summary>
    private static string NegatedText(List<QueryToken> expression)
    {
        int end = FirstOperandEnd(expression);
        while (end + 2 < expression.Count
            && expression[end].IsAdditive
            && expression[end + 1].Kind == QueryTokenKind.Number
            && expression[end + 2] is { Kind: QueryTokenKind.Operator, Operator: '%' })
        {
            end += 3;
        }

        string text = "-(" + Join(expression.GetRange(0, end)) + ")";
        return end < expression.Count ? text + " " + Join(expression.GetRange(end, expression.Count - end)) : text;
    }

    /// <summary>Index of the first binary '+' or '-' outside parentheses, or the count when there is none.</summary>
    private static int FirstOperandEnd(List<QueryToken> expression)
    {
        int depth = 0;
        for (int k = 0; k < expression.Count; k++)
        {
            QueryToken token = expression[k];
            if (token is { Kind: QueryTokenKind.Operator, Operator: '(' }) depth++;
            else if (token is { Kind: QueryTokenKind.Operator, Operator: ')' }) depth = Math.Max(0, depth - 1);
            else if (token.IsAdditive && depth == 0 && k > 0 && expression[k - 1].EndsOperand) return k;
        }
        return expression.Count;
    }

    private static string Join(IEnumerable<QueryToken> tokens) => string.Join(' ', tokens.Select(t => t.Text));

    private static QueryParseStatus Map(EvaluationStatus status) => status switch
    {
        EvaluationStatus.InvalidNumber => QueryParseStatus.InvalidNumber,
        EvaluationStatus.DivisionByZero => QueryParseStatus.DivisionByZero,
        EvaluationStatus.NotFinite => QueryParseStatus.NotFinite,
        _ => QueryParseStatus.SyntaxError,
    };
}
