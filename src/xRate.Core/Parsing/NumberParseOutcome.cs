namespace xRate.Core.Parsing;

/// <summary>Outcome of an exact (decimal) number parse.</summary>
internal enum NumberParseOutcome
{
    Success,

    /// <summary>Not a number in the given culture.</summary>
    Invalid,

    /// <summary>A number, but outside the decimal range.</summary>
    OutOfRange,
}
