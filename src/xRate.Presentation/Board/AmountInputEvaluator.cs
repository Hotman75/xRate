using System.Globalization;
using System.Text.RegularExpressions;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Core.Parsing;

namespace xRate.Presentation.Board;

/// <summary>Reading of the source input (v1.1 behavior).</summary>
/// <param name="Amount">Amount read; null if the input is empty, incomplete or invalid.</param>
/// <param name="Error">Cause of the invalidity; <see cref="BoardInputError.None"/> if the input is valid, empty or incomplete.</param>
/// <param name="Currency">Currency typed in the text ("100 usd"), normalized; null if none.</param>
internal readonly record struct SourceInput(double? Amount, BoardInputError Error, string? Currency)
{
    /// <summary>True when the amount exceeds <see cref="AmountLimits"/> ("Amount too high").</summary>
    public bool IsTooHigh => Error == BoardInputError.AmountTooHigh;
}

/// <summary>Evaluation of the texts typed in the source card and in a row.</summary>
internal static partial class AmountInputEvaluator
{
    /// <summary>
    /// Source input, as in v1.1 (<see cref="InputParser"/>): expressions, symbols and codes,
    /// a lone currency is worth 1. A rejected input is classified (<see cref="ClassifyInvalid"/>).
    /// </summary>
    public static SourceInput EvaluateSource(string text, CultureInfo culture)
    {
        text ??= string.Empty;
        var status = InputParser.TryParse(text, culture, out double amount, out string from, out _);
        return status switch
        {
            ParseResult.InvalidAmount => new SourceInput(null, ClassifyInvalid(text, culture), null),
            ParseResult.Incomplete => new SourceInput(null, BoardInputError.None, null),
            _ => new SourceInput(amount, BoardInputError.None, string.IsNullOrEmpty(from) ? null : from),
        };
    }

    /// <summary>
    /// Source input. The final date clause is removed first (<see cref="QueryDateParser"/>:
    /// a text without a clause is left unchanged); an invalid clause is a date error. The rest is read by
    /// <see cref="QueryParser"/>: if it adds at least two distinct currencies, it is a multi-currency query
    /// (the v1 reader strips letters and would read "100 usd + 50 gbp" as 150 USD). Otherwise the v1 reading
    /// (<see cref="EvaluateSource(string, CultureInfo)"/>) applies: a v1 input behaves as before, except magnitudes and
    /// a leading percentage ("2k eur", "15% of 200"), read by the parser (<see cref="QueryAmountReading"/>). Several
    /// targets ("100 usd to eur, gbp", "15€$¥£") keep the first one.
    /// </summary>
    public static BoardInput EvaluateBoard(string text, CultureInfo culture, DateOnly today)
    {
        text ??= string.Empty;
        if (string.IsNullOrWhiteSpace(text)) return new BoardInput(EvaluateSource(text, culture), null, null);

        QueryDateResult dated = QueryDateParser.Extract(text, culture, today);
        if (!dated.IsSuccess) return new BoardInput(new SourceInput(null, DateErrorOf(dated.Status), null), null, null);

        string body = dated.Text;
        ConversionQuery? parsed = QueryParser.Parse(body, culture, today) is { IsSuccess: true, Query: { } q } ? q : null;
        if (parsed is not null && IsMultiCurrency(parsed))
        {
            return new BoardInput(new SourceInput(null, BoardInputError.None, null), parsed, dated.AsOf, parsed.Target);
        }
        // Magnitudes and "15% of 200": only the parser reads their amount (QueryAmountReading).
        var source = QueryAmountReading.Correct(parsed, EvaluateSource(body, culture));
        return new BoardInput(source, null, dated.AsOf, SimpleTarget(parsed, source));
    }

    /// <summary>
    /// Target of a single-currency input: the <see cref="QueryParser"/> target, only
    /// when its single term has the same currency as the v1 reading (<see cref="SourceInput.Currency"/>) and the target
    /// differs from it. "150 eur usd" → USD; "100 to eur" (term without currency) keeps its v1 behavior → null.
    /// </summary>
    internal static CurrencyCode? SimpleTarget(ConversionQuery? query, SourceInput source)
    {
        if (query is not { Target: { IsEmpty: false } target, Terms.Count: 1 }) return null;
        if (query.Terms[0].Currency is not { IsEmpty: false } term || source.Currency is not { } from) return null;
        if (!string.Equals(term.Value, from, StringComparison.OrdinalIgnoreCase)) return null;
        return string.Equals(target.Value, from, StringComparison.OrdinalIgnoreCase) ? null : target;
    }

    /// <summary>
    /// Text without its final date clause (valid or not); unchanged without a clause. The remembered
    /// text (LastAmountText) and the text after the date is removed do not keep one.
    /// </summary>
    public static string StripDateClause(string text, CultureInfo culture, DateOnly today) =>
        string.IsNullOrWhiteSpace(text) ? text ?? string.Empty : QueryDateParser.Extract(text, culture, today).Text;

    /// <summary>True when the terms carry at least two distinct explicit currencies.</summary>
    internal static bool IsMultiCurrency(ConversionQuery query)
    {
        string? first = null;
        foreach (var term in query.Terms)
        {
            if (term.Currency is not { IsEmpty: false } code) continue;
            if (first is null) first = code.Value;
            else if (!string.Equals(first, code.Value, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    private static BoardInputError DateErrorOf(QueryParseStatus status) => status switch
    {
        QueryParseStatus.DateInFuture => BoardInputError.DateInFuture,
        QueryParseStatus.DateTooOld => BoardInputError.DateTooOld,
        _ => BoardInputError.InvalidDate,
    };

    /// <summary>
    /// Input in a row: amounts and expressions only (no codes or symbols),
    /// within the limits of <see cref="AmountLimits"/>. Null if invalid.
    /// </summary>
    public static double? EvaluateRow(string text, CultureInfo culture)
    {
        var result = ExpressionEvaluator.Evaluate(text, culture);
        return result.IsSuccess && AmountLimits.IsWithinLimit(result.Value) ? result.Value : null;
    }

    /// <summary>
    /// Cause of an <see cref="ParseResult.InvalidAmount"/>, on the calculation part of the text (letters and symbols
    /// removed, like <see cref="InputParser"/>): a readable amount (including the first number of an
    /// expression being typed) is necessarily out of limits; otherwise the evaluator status decides.
    /// </summary>
    private static BoardInputError ClassifyInvalid(string text, CultureInfo culture)
    {
        string math = CurrencyPart().Replace(text, " ").Trim();
        if (InputParser.TryExtractAmount(math, culture, out _)) return BoardInputError.AmountTooHigh;

        return ExpressionEvaluator.Evaluate(math, culture).Status switch
        {
            EvaluationStatus.DivisionByZero => BoardInputError.DivisionByZero,
            EvaluationStatus.NotFinite or EvaluationStatus.Success => BoardInputError.AmountTooHigh,
            _ => BoardInputError.InvalidExpression,
        };
    }

    /// <summary>Same pattern as <see cref="InputParser"/> to isolate the calculation part.</summary>
    [GeneratedRegex(@"[a-zA-Z\p{Sc}]+")]
    private static partial Regex CurrencyPart();
}
