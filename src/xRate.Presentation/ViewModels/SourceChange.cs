using xRate.Core.Currencies;
using xRate.Presentation.Board;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Source currency change, common to the source card (<see cref="SourceCardViewModel.ChangeSource"/>)
/// and the picker (<see cref="CurrencyPickerSession"/>): choosing the current source does nothing.
/// </summary>
internal static class SourceChange
{
    /// <summary>Makes <paramref name="code"/> the source; false if it is already the source.</summary>
    public static bool Apply(IBoardController board, CurrencyCode code)
    {
        ArgumentNullException.ThrowIfNull(board);
        if (code == board.State.Source) return false;
        board.SetSource(code);
        return true;
    }
}
