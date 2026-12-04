using xRate.Core.Board;
using xRate.Core.Currencies;

namespace xRate.Presentation.Board;

/// <summary>
/// Target currency of the board, a single rule shared by the chart, the default pair, the result announcement
/// and the copies of the source card "..." menu: selected favorite, otherwise the first one; null without a favorite
/// or when the target is the source currency.
/// </summary>
internal static class BoardTarget
{
    /// <summary>Target currency code; null without a target.</summary>
    public static CurrencyCode? CodeOf(BoardState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        CurrencyCode? quote = state.Selected ?? (state.Quotes.Count > 0 ? state.Quotes[0].Currency.Code : null);
        return quote is { } q && q != state.Source ? q : null;
    }

    /// <summary>Quote (amount, rate) of the target currency; null without a target or when it is not in the list.</summary>
    public static FavoriteQuote? QuoteOf(BoardState state)
    {
        if (CodeOf(state) is not { } code) return null;
        foreach (var quote in state.Quotes)
        {
            if (quote.Currency.Code == code) return quote;
        }
        return null;
    }
}
