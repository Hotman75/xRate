using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Error message of the source input according to its cause (<see cref="BoardState.ErrorKind"/>, qualified by the controller).
/// </summary>
internal static class SourceInputErrors
{
    /// <summary>
    /// Localized text according to the cause (amount too high, division by zero, unreadable expression);
    /// without a qualified cause, <see cref="BoardState.Error"/> as provided by the controller.
    /// Null without an error or when a row drives.
    /// </summary>
    public static string? MessageOf(BoardState state, IAppTexts texts)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(texts);
        if (state.Error is null || !state.Driver.IsSource) return state.Error;

        return state.ErrorKind switch
        {
            BoardInputError.AmountTooHigh => texts.AmountTooHigh,
            BoardInputError.DivisionByZero => texts.DivisionByZero,
            BoardInputError.InvalidExpression => texts.InvalidExpression,
            BoardInputError.InvalidDate => texts.InvalidDate,
            BoardInputError.DateInFuture => texts.DateInFuture,
            BoardInputError.DateTooOld => texts.NoRatesBefore,
            _ => state.Error,
        };
    }
}
