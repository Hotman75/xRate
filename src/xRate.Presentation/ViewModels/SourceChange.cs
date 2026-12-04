using xRate.Core.Currencies;
using xRate.Presentation.Board;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Changement de la devise source, commun à la carte source (<see cref="SourceCardViewModel.ChangeSource"/>)
/// et au sélecteur (<see cref="CurrencyPickerSession"/>) : choisir la source actuelle ne fait rien.
/// </summary>
internal static class SourceChange
{
    /// <summary>Fait de <paramref name="code"/> la source ; false si c'est déjà la source.</summary>
    public static bool Apply(IBoardController board, CurrencyCode code)
    {
        ArgumentNullException.ThrowIfNull(board);
        if (code == board.State.Source) return false;
        board.SetSource(code);
        return true;
    }
}
