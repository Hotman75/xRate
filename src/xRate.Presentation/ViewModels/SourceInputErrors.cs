using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Message d'erreur de la saisie source selon sa cause (<see cref="BoardState.ErrorKind"/>, qualifiée par le contrôleur).
/// </summary>
internal static class SourceInputErrors
{
    /// <summary>"Can't divide by zero" (référence anglaise de <see cref="IAppTexts.DivisionByZero"/>).</summary>
    public const string DivisionByZeroText = "Can't divide by zero";

    /// <summary>
    /// Texte localisé pour une division par zéro ou une expression illisible ; sinon <see cref="BoardState.Error"/>
    /// (« Amount too high », fourni par le contrôleur). Null sans erreur ou quand une ligne pilote.
    /// </summary>
    public static string? MessageOf(BoardState state, IAppTexts texts)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(texts);
        if (state.Error is null || !state.Driver.IsSource) return state.Error;

        return state.ErrorKind switch
        {
            BoardInputError.DivisionByZero => texts.DivisionByZero,
            BoardInputError.InvalidExpression => texts.InvalidExpression,
            _ => state.Error,
        };
    }
}
