using xRate.Core.Currencies;
using xRate.Core.Parsing;

namespace xRate.Presentation.Palette;

/// <summary>
/// Amount without any currency on the xRate page ("100", "10+5"): converted from the favorites source to the
/// favorites (at most <see cref="ConversionQuery.MaxTargets"/>), as a query with several targets. Pure.
/// </summary>
public static class PaletteAmountOnly
{
    /// <summary>
    /// <paramref name="intent"/> rewritten as "100 {source} to {favorite 1}, {favorite 2}…" when it is an amount-only
    /// conversion (<see cref="ConversionQuery.IsAmountOnly"/>) and there is a favorite other than the source;
    /// <paramref name="intent"/> itself otherwise (no favorite: default pair, as before).
    /// </summary>
    public static PaletteIntent ToFavorites(PaletteIntent intent, PaletteFavoritesState favorites, PaletteContext context)
    {
        ArgumentNullException.ThrowIfNull(intent);
        ArgumentNullException.ThrowIfNull(favorites);
        ArgumentNullException.ThrowIfNull(context);
        if (intent.Kind != PaletteIntentKind.Convert || intent.Query is not { IsAmountOnly: true, Terms.Count: > 0 } query) return intent;

        CurrencyCode source = favorites.Source.IsEmpty ? context.DefaultSource : favorites.Source;
        if (source.IsEmpty) return intent;

        var targets = new List<CurrencyCode>(ConversionQuery.MaxTargets);
        foreach (CurrencyCode code in favorites.Favorites)
        {
            if (code.IsEmpty || code == source || targets.Contains(code)) continue;
            targets.Add(code);
            if (targets.Count == ConversionQuery.MaxTargets) break;
        }
        if (targets.Count == 0) return intent;

        ConversionTerm[] terms = [.. query.Terms.Select(t => t with { Currency = source })];
        return intent with
        {
            Query = query with
            {
                Terms = terms,
                Target = targets[0],
                ExtraTargets = targets.Count > 1 ? [.. targets.Skip(1)] : [],
                AlternativeReading = query.AlternativeReading is { } other
                    ? other with { Terms = [.. other.Terms.Select(t => t with { Currency = source })], Target = targets[0], ExtraTargets = [] }
                    : null,
            },
        };
    }
}
