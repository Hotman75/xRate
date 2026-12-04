namespace xRate.Core.Parsing;

/// <summary>Outcome of an expression evaluation.</summary>
public enum EvaluationStatus
{
    /// <summary>The expression was evaluated.</summary>
    Success,

    /// <summary>Nothing to evaluate (empty or blank text).</summary>
    Empty,

    /// <summary>Malformed or incomplete expression ("10 +", "2 3", unknown character).</summary>
    SyntaxError,

    /// <summary>A number could not be read in the given culture ("1,2,3").</summary>
    InvalidNumber,

    /// <summary>Division by zero ("10/0", "0/0").</summary>
    DivisionByZero,

    /// <summary>A result (final or intermediate) is NaN, infinite or out of range.</summary>
    NotFinite,
}
