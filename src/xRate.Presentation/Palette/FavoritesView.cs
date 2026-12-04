using xRate.Core.Currencies;
using xRate.Core.Parsing;

namespace xRate.Presentation.Palette;

/// <summary>
/// What the favorites page shows for a query: <paramref name="Amount"/> in <paramref name="Source"/>, and the typed
/// target (<paramref name="Target"/>, shown first). <paramref name="MissingCode"/>: a term whose rate is unknown.
/// </summary>
internal sealed record FavoritesView(double Amount, CurrencyCode Source, CurrencyCode? Target, string? MissingCode)
{
    /// <summary>
    /// Reads the favorites page query: empty = 1 source; "250" = 250 source; "250 gbp" = 250 GBP (source replaced
    /// for the view); "100 usd + 50 eur" = their total in the source; a typed target ("to jpy") is shown first.
    /// </summary>
    public static FavoritesView Read(PaletteIntent intent, PaletteFavoritesState favorites, PaletteRateLookup rates)
    {
        if (intent.Kind != PaletteIntentKind.Convert || intent.Query is not { Terms.Count: > 0 } query)
        {
            return new FavoritesView(1, favorites.Source, null, null);
        }

        CurrencyCode? target = query.Target;
        if (query.Terms is [{ Currency: { } single } term])
        {
            return new FavoritesView(term.Amount, single, target, null);
        }

        CurrencyCode source = favorites.Source;
        double total = 0;
        foreach (ConversionTerm t in query.Terms)
        {
            CurrencyCode from = t.Currency ?? source;
            if (PaletteCalculator.RateOf(from, source, rates) is not { } rate) return new FavoritesView(0, source, target, from.Value);
            total += t.Amount * rate;
        }
        return new FavoritesView(total, source, target, null);
    }
}
