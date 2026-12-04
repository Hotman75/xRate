namespace xRate.Presentation.Board;

/// <summary>Cause of the source input error (<see cref="BoardState.ErrorKind"/>).</summary>
public enum BoardInputError
{
    /// <summary>No error (input valid, empty or incomplete).</summary>
    None,

    /// <summary>Amount outside the limits of <c>AmountLimits</c>, or non-finite result ("Amount too high", v1.1).</summary>
    AmountTooHigh,

    /// <summary>Division by zero ("10/0").</summary>
    DivisionByZero,

    /// <summary>Unreadable expression (no usable number).</summary>
    InvalidExpression,

    /// <summary>Unreadable date clause ("Invalid date").</summary>
    InvalidDate,

    /// <summary>Future date ("Date is in the future").</summary>
    DateInFuture,

    /// <summary>Date before Jan 4, 1999 ("No rates before Jan 4, 1999").</summary>
    DateTooOld,
}
