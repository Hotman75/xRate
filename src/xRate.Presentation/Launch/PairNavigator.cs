using xRate.Core.Currencies;
using xRate.Core.Settings;
using xRate.Presentation.Board;

namespace xRate.Presentation.Launch;

/// <summary>
/// Opens the pair of an activation (notification click, widget, <c>xrate://pair</c>) on the board:
/// source = base; quote added to the favorites when absent (favorites full: source only); quote selected.
/// Call on the UI thread, after the main window is shown.
/// </summary>
public static class PairNavigator
{
    /// <summary>Applies <paramref name="request"/> to <paramref name="board"/>.</summary>
    public static PairNavigationResult Open(IBoardController board, ActivationRequest request)
    {
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(request);

        if (!request.HasPair) return PairNavigationResult.MainOnly;
        var @base = CurrencyCode.Parse(request.Base!);
        var quote = CurrencyCode.Parse(request.Quote!);
        if (@base == quote) return PairNavigationResult.MainOnly;

        if (board.State.Source != @base) board.SetSource(@base);

        if (!ContainsFavorite(board.State, quote))
        {
            var added = board.AddFavorite(quote);
            if (added is not (AddFavoriteResult.Added or AddFavoriteResult.AlreadyPresent))
                return PairNavigationResult.OpenedWithoutFavorite;
        }

        board.Select(quote);
        return PairNavigationResult.Opened;
    }

    private static bool ContainsFavorite(BoardState state, CurrencyCode code)
    {
        foreach (var quote in state.Quotes)
        {
            if (quote.Currency.Code == code) return true;
        }
        return false;
    }
}
