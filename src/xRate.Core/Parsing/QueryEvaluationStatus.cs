namespace xRate.Core.Parsing;

/// <summary>Outcome of <see cref="QueryEvaluator.Evaluate(ConversionQuery, Func{string, string, double?})"/>.</summary>
/// <remarks>
/// Arithmetic errors (division by zero, invalid number) are reported earlier by <see cref="QueryParser.Parse"/>
/// (<see cref="QueryParseStatus.DivisionByZero"/>…), since the amounts of a <see cref="ConversionQuery"/> are already evaluated.
/// </remarks>
public enum QueryEvaluationStatus
{
    /// <summary>The total was computed.</summary>
    Success,

    /// <summary>The query has no term.</summary>
    NoTerms,

    /// <summary>A term or the target has no currency and no default was given ("100", "100 usd" without default target).</summary>
    MissingCurrency,

    /// <summary>A currency code is not recognized (<c>CurrencyService.IsValidCurrencyCode</c>); see <see cref="QueryEvaluation.From"/>.</summary>
    UnknownCurrency,

    /// <summary>No usable rate (null, zero, negative, NaN or infinite) for <see cref="QueryEvaluation.From"/> → <see cref="QueryEvaluation.To"/>.</summary>
    MissingRate,

    /// <summary>The total is NaN or infinite.</summary>
    NotFinite,
}
