using xRate.Core.Currencies;
using xRate.Core.Parsing;
using xRate.Presentation.Conversions;
using xRate.Presentation.Palette.Search;

namespace xRate.Presentation.Palette;

/// <summary>
/// Past dates on the favorites page (Lot E, E5): the dated rates a query needs and the row shown while they load.
/// The rows themselves come from <see cref="FavoritesAdjustment.BuildDated"/>. Pure, no I/O.
/// </summary>
/// <remarks>
/// Same reading as the undated page: "250 on 2024-03-01" = 250 in the favorites source; "250 gbp on …" = 250 GBP;
/// "100 usd + 50 eur on …" = their total in the source. Dated rates are exact pairs (no cross rate), so the pairs are
/// term → source of the view (multi-term total), then source of the view → typed target and each favorite.
/// </remarks>
public static class FavoritesDated
{
    /// <summary>Requested date of <paramref name="intent"/> on the favorites page; null for an undated or invalid query.</summary>
    public static DateOnly? AsOfOf(PaletteIntent intent)
    {
        ArgumentNullException.ThrowIfNull(intent);
        return intent.Kind == PaletteIntentKind.Convert ? intent.Query?.AsOf : null;
    }

    /// <summary>Distinct non-identity pairs whose dated rates the rows of <paramref name="intent"/> need.</summary>
    public static IReadOnlyList<PaletteRatePair> Pairs(PaletteIntent intent, PaletteFavoritesState favorites)
    {
        ArgumentNullException.ThrowIfNull(intent);
        ArgumentNullException.ThrowIfNull(favorites);
        var pairs = new List<PaletteRatePair>();
        if (intent.Kind != PaletteIntentKind.Convert || intent.Query is not { } query) return pairs;

        CurrencyCode source;
        if (query.Terms is [{ Currency: { } single }])
        {
            source = single;
        }
        else
        {
            source = favorites.Source;
            foreach (ConversionTerm term in query.Terms) Add(pairs, term.Currency ?? source, source);
        }

        if (query.Target is { } target) Add(pairs, source, target);
        foreach (CurrencyCode code in favorites.Favorites) Add(pairs, source, code);
        return pairs;

        static void Add(List<PaletteRatePair> list, CurrencyCode from, CurrencyCode to)
        {
            if (from.IsEmpty || to.IsEmpty || from == to) return;
            var pair = new PaletteRatePair(from, to);
            if (!list.Contains(pair)) list.Add(pair);
        }
    }

    /// <summary>Row shown while the dated rates load: "Loading rates…" / "Rates of Mar 1, 2024".</summary>
    public static IReadOnlyList<PaletteRow> Pending(DateOnly asOf, PaletteContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        IPaletteTexts texts = context.Texts;
        return
        [
            new PaletteRow(
                PaletteRowKind.Info, texts.LoadingRates, texts.RatesOf(ConversionDateFormatter.LongDate(asOf, context.Culture)),
                null, PaletteActions.None, PaletteActions.V1Menu(texts, false), []),
        ];
    }
}
