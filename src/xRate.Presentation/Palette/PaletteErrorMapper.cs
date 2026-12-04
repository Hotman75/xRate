using xRate.Core.Currencies;
using xRate.Core.Parsing;

namespace xRate.Presentation.Palette;

/// <summary>Maps the failures of <see cref="QueryParser"/> and <see cref="PaletteCalculator"/> to <see cref="PaletteErrorKind"/>.</summary>
internal static class PaletteErrorMapper
{
    /// <summary>Error of a failed parse (<see cref="QueryParseStatus.Success"/> and <see cref="QueryParseStatus.Empty"/> excluded).</summary>
    public static PaletteErrorKind FromParse(QueryParseStatus status) => status switch
    {
        QueryParseStatus.AmountTooLarge or QueryParseStatus.NotFinite => PaletteErrorKind.AmountTooHigh,
        QueryParseStatus.DivisionByZero => PaletteErrorKind.DivisionByZero,
        QueryParseStatus.UnknownCurrency => PaletteErrorKind.UnknownCurrency,
        QueryParseStatus.AmbiguousCurrency => PaletteErrorKind.AmbiguousCurrency,
        QueryParseStatus.MissingTarget => PaletteErrorKind.MissingTarget,
        QueryParseStatus.InvalidDate => PaletteErrorKind.InvalidDate,
        QueryParseStatus.DateInFuture => PaletteErrorKind.DateInFuture,
        QueryParseStatus.DateTooOld => PaletteErrorKind.DateTooOld,
        _ => PaletteErrorKind.AmountError, // SyntaxError, InvalidNumber
    };

    /// <summary>True when <paramref name="error"/> carries a word or code shown in its text.</summary>
    public static bool KeepsDetail(PaletteErrorKind error) =>
        error is PaletteErrorKind.UnknownCurrency or PaletteErrorKind.AmbiguousCurrency or PaletteErrorKind.MissingRate
        or PaletteErrorKind.MissingDatedRate;

    /// <summary>
    /// Currencies <paramref name="detail"/> may mean for an <see cref="PaletteErrorKind.AmbiguousCurrency"/> error
    /// (ambiguous currency); empty for any other error.
    /// </summary>
    public static IReadOnlyList<CurrencyCode> Candidates(PaletteErrorKind error, string? detail) =>
        error == PaletteErrorKind.AmbiguousCurrency ? PaletteAmbiguityCandidates.For(detail) : [];

    /// <summary>Error of a failed computation (<see cref="QueryEvaluationStatus.Success"/> excluded).</summary>
    public static PaletteErrorKind FromEvaluation(QueryEvaluationStatus status) => status switch
    {
        QueryEvaluationStatus.MissingRate => PaletteErrorKind.MissingRate,
        QueryEvaluationStatus.MissingCurrency => PaletteErrorKind.MissingTarget,
        QueryEvaluationStatus.UnknownCurrency => PaletteErrorKind.UnknownCurrency,
        QueryEvaluationStatus.NotFinite => PaletteErrorKind.AmountTooHigh,
        _ => PaletteErrorKind.AmountError, // NoTerms
    };
}
