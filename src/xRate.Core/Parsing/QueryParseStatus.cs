namespace xRate.Core.Parsing;

/// <summary>Outcome of <see cref="QueryParser.Parse"/>.</summary>
public enum QueryParseStatus
{
    /// <summary>The query was parsed.</summary>
    Success,

    /// <summary>Nothing to parse (empty or blank text).</summary>
    Empty,

    /// <summary>Malformed query ("100 usd eur gbp", "10 +", unknown character, two connectors).</summary>
    SyntaxError,

    /// <summary>A number could not be read in the given culture ("1,2,3").</summary>
    InvalidNumber,

    /// <summary>Division by zero in an amount ("10/0 eur").</summary>
    DivisionByZero,

    /// <summary>An amount is NaN, infinite or out of range.</summary>
    NotFinite,

    /// <summary>An amount exceeds <see cref="AmountLimits.MaxAbsoluteAmount"/>.</summary>
    AmountTooLarge,

    /// <summary>A word or symbol is neither a currency nor a connector ("100 usd please"); see <see cref="QueryParseResult.Detail"/>.</summary>
    UnknownCurrency,

    /// <summary>A word names several currencies ("argent", "franc", "peso"); see <see cref="QueryParseResult.Detail"/>.</summary>
    AmbiguousCurrency,

    /// <summary>A connector without target currency ("100 usd to").</summary>
    MissingTarget,

    // Phase 7b, date clause (QueryDateParser). Added at the end: the existing values keep their numbers.

    /// <summary>The date of the clause cannot be read ("on 2024-13-45"); see <see cref="QueryParseResult.Detail"/>.</summary>
    InvalidDate,

    /// <summary>The date of the clause is after today.</summary>
    DateInFuture,

    /// <summary>The date of the clause is before <see cref="QueryDateParser.MinDate"/> (no rates before Jan 4, 1999).</summary>
    DateTooOld,
}
