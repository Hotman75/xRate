using xRate.Core.Currencies;
using xRate.Presentation.Board;

namespace xRate.Presentation.Launch;

/// <summary>
/// First half of <c>xrate://alert</c>: both codes must be in the currency catalog, then the pair is opened like
/// <c>xrate://pair</c> (<see cref="PairNavigator"/>). The caller opens the alert editor for
/// <see cref="ActivationRequest.Quote"/> unless the result is <see cref="PairNavigationResult.MainOnly"/>.
/// Call on the UI thread, after the main window is shown.
/// </summary>
public static class AlertLinkNavigator
{
    /// <summary>
    /// Opens the pair of an alert request; <see cref="PairNavigationResult.MainOnly"/> (board untouched) when it is
    /// not an alert request, has no valid pair or names a currency the catalog does not know.
    /// </summary>
    public static PairNavigationResult Open(IBoardController board, ICurrencyCatalog catalog, ActivationRequest request)
    {
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(request);

        if (!request.CreateAlert || !request.HasPair) return PairNavigationResult.MainOnly;
        if (!catalog.TryGet(request.Base!, out _) || !catalog.TryGet(request.Quote!, out _))
            return PairNavigationResult.MainOnly;
        return PairNavigator.Open(board, request);
    }
}
