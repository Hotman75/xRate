using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Message d'erreur de la saisie source selon sa cause (<see cref="BoardState.ErrorKind"/>, qualifiée par le contrôleur).
/// </summary>
internal static class SourceInputErrors
{
    /// <summary>
    /// Texte localisé selon la cause (montant trop élevé, division par zéro, expression illisible) ;
    /// sans cause qualifiée, <see cref="BoardState.Error"/> tel que fourni par le contrôleur.
    /// Null sans erreur ou quand une ligne pilote.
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
