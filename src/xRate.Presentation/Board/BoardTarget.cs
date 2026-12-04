using xRate.Core.Board;
using xRate.Core.Currencies;

namespace xRate.Presentation.Board;

/// <summary>
/// Devise cible du tableau, règle unique partagée par le graphe, la paire par défaut, l'annonce du résultat
/// et les copies du menu « … » de la carte source : favorite sélectionnée, sinon la 1re ; null sans favorite
/// ou quand la cible est la devise source.
/// </summary>
internal static class BoardTarget
{
    /// <summary>Code de la devise cible ; null sans cible.</summary>
    public static CurrencyCode? CodeOf(BoardState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        CurrencyCode? quote = state.Selected ?? (state.Quotes.Count > 0 ? state.Quotes[0].Currency.Code : null);
        return quote is { } q && q != state.Source ? q : null;
    }

    /// <summary>Cotation (montant, taux) de la devise cible ; null sans cible ou quand elle n'est pas dans la liste.</summary>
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
