using xRate.Core.Currencies;
using xRate.Core.Rates.Adjustments;
using xRate.Presentation.Palette.Search;

namespace xRate.Presentation.Palette;

/// <summary>
/// Favorites rows with the fee and custom rates of preferences.json applied, exactly as the
/// main page and the fallback result do (<c>AdjustedResult</c> of the extension: <see cref="PaletteAdjustments.Decorate"/>
/// on the lookup, <see cref="PaletteAdjustments.Tags(IReadOnlyList{PaletteRatePair}, RateAdjustment?, DateOnly?, DateOnly?, PaletteContext)"/>
/// on the rows). Pure, no I/O.
/// </summary>
/// <remarks>
/// <para>Each favorite row "250 EUR → USD" shows the amount the main page gives for "250 eur to usd": rate of the pair
/// with the adjustment (custom rate both ways without fee, otherwise market rate × (1 − fee/100)), and the same tags
/// ("incl. 2.5% fee", "custom rate").</para>
/// <para>The total of a multi-term query ("100 usd + 50 gbp") is read in the source at market rates, so the fee is taken
/// once, on the favorite pair. <see cref="Build"/> refuses dated queries (no "rate of ..." tag there);
/// <see cref="BuildDated"/> shows them over dated rates.</para>
/// </remarks>
public static class FavoritesAdjustment
{
    /// <summary>
    /// Favorites rows for <paramref name="intent"/> over <paramref name="rates"/> (market rates of the cache) adjusted by
    /// <paramref name="adjustment"/>; same rows as <see cref="FavoritesRowComposer"/> when there is no adjustment.
    /// </summary>
    public static IReadOnlyList<PaletteRow> Build(
        PaletteIntent intent,
        PaletteFavoritesState favorites,
        PaletteContext context,
        PaletteRateLookup rates,
        RateAdjustment? adjustment,
        ICurrencyCatalog? catalog)
    {
        ArgumentNullException.ThrowIfNull(intent);
        ArgumentNullException.ThrowIfNull(favorites);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(rates);

        if (adjustment is null || adjustment.IsNone) return FavoritesRowComposer.Build(intent, favorites, context, rates, catalog);

        // Today's rates only (dated queries are refused by the page): ForDate(null) keeps the custom rates.
        RateAdjustment today = adjustment.ForDate(null);
        PaletteRateLookup adjusted = PaletteAdjustments.Decorate(rates, today);
        return FavoritesRowComposer.Build(
            intent, favorites, context, rates, catalog, adjusted, (from, to) => TagsOf(from, to, today, context),
            feeOf: (from, to) => FeeOf(from, to, today));
    }

    /// <summary>
    /// Favorites rows of a dated query over the dated rates <paramref name="dated"/> (pairs of
    /// <see cref="FavoritesDated.Pairs"/>), never today's rates. As on the main page, custom rates are ignored for a past
    /// date and the fee stays; each favorite row is tagged "rate of …" (effective date when earlier).
    /// An undated <paramref name="dated"/> set gives the rows of <see cref="Build"/> over its rates.
    /// </summary>
    public static IReadOnlyList<PaletteRow> BuildDated(
        PaletteIntent intent,
        PaletteFavoritesState favorites,
        PaletteContext context,
        PaletteRateSet dated,
        RateAdjustment? adjustment,
        ICurrencyCatalog? catalog)
    {
        ArgumentNullException.ThrowIfNull(intent);
        ArgumentNullException.ThrowIfNull(favorites);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(dated);

        if (dated.AsOf is not { } asOf) return Build(intent, favorites, context, dated.Lookup, adjustment, catalog);

        RateAdjustment? forDate = adjustment?.ForDate(asOf);
        PaletteRateLookup values = PaletteAdjustments.Decorate(dated.Lookup, forDate);
        return FavoritesRowComposer.Build(
            intent, favorites, context, dated.Lookup, catalog, values,
            (from, to) => PaletteAdjustments.Tags([new PaletteRatePair(from, to)], forDate, asOf, EffectiveOf(dated, from, to, asOf), context),
            acceptDated: true,
            feeOf: (from, to) => FeeOf(from, to, forDate));
    }

    /// <summary>Fee percent applied to <paramref name="from"/> → <paramref name="to"/> (no custom rate there); null otherwise.</summary>
    private static double? FeeOf(CurrencyCode from, CurrencyCode to, RateAdjustment? adjustment) =>
        adjustment is { IsNone: false } a && RateAdjuster.KindOf(from.Value, to.Value, a) == RateAdjustmentKind.Fee
            ? a.FeePercent
            : null;

    /// <summary>Effective date of the dated pair when earlier than <paramref name="asOf"/>; null otherwise.</summary>
    private static DateOnly? EffectiveOf(PaletteRateSet dated, CurrencyCode from, CurrencyCode to, DateOnly asOf) =>
        dated.DatedRates.TryGetValue(new PaletteRatePair(from, to), out var rate) && rate.Effective < asOf ? rate.Effective : null;

    /// <summary>Tags of the favorite pair <paramref name="from"/> → <paramref name="to"/> (as the main page tags its result).</summary>
    private static IReadOnlyList<string> TagsOf(CurrencyCode from, CurrencyCode to, RateAdjustment adjustment, PaletteContext context) =>
        PaletteAdjustments.Tags([new PaletteRatePair(from, to)], adjustment, null, null, context);
}
