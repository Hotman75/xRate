namespace xRate.Presentation.Palette;

/// <summary>Why a palette query or its computation failed (one text of <see cref="IPaletteTexts"/> each).</summary>
public enum PaletteErrorKind
{
    /// <summary>"Amount too high" (amount out of limits or not finite).</summary>
    AmountTooHigh,

    /// <summary>"Amount Error" (unreadable amount or expression).</summary>
    AmountError,

    /// <summary>"Unknown currency “xyz”" (<see cref="PaletteIntent.ErrorDetail"/> = the word).</summary>
    UnknownCurrency,

    /// <summary>"“peso” is ambiguous…" (<see cref="PaletteIntent.ErrorDetail"/> = the word).</summary>
    AmbiguousCurrency,

    /// <summary>Division by zero ("10/0").</summary>
    DivisionByZero,

    /// <summary>No target currency and no usable default.</summary>
    MissingTarget,

    /// <summary>No rate for a currency (<see cref="PaletteIntent.ErrorDetail"/> = the code).</summary>
    MissingRate,

    // Phase 7b, dated queries. Added at the end: the existing values keep their numbers.

    /// <summary>"Invalid date" (unreadable date clause).</summary>
    InvalidDate,

    /// <summary>"Date is in the future".</summary>
    DateInFuture,

    /// <summary>"No rates before Jan 4, 1999".</summary>
    DateTooOld,

    /// <summary>"No rate for BTC on Mar 1, 2024" (<see cref="PaletteIntent.ErrorDetail"/> = the code).</summary>
    MissingDatedRate
}
