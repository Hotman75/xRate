using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Search;
using xRateExt.Helpers;
using xRateExt.Hosting;

namespace xRateExt.Pages.Favorites;

/// <summary>
/// Rows of the favorites page with the Lot E additions: past dates over dated rates (E5, "Loading rates…" while they
/// load, fetched once per query), the 7-day change tag (E1, <see cref="IHistoryService.GetSparklinesAsync"/>, fetched
/// once per source and favorites list per day), History and Move up / Move down (E2, E6). <paramref name="redraw"/>
/// of the constructor runs when a background fetch ends. Errors of <see cref="Build"/> reach the page redraw, which logs them.
/// </summary>
internal sealed class FavoritesRowsBuilder
{
    private readonly PaletteHost _host;
    private readonly Action _redraw;
    private readonly LatestKeyFetch<PaletteRateSet> _dated = new();
    private readonly LatestKeyFetch<IReadOnlyDictionary<string, RateSeries>> _week = new();

    public FavoritesRowsBuilder(PaletteHost host, Action redraw)
    {
        _host = host;
        _redraw = redraw;
    }

    /// <summary>
    /// Phase 11 review: after a successful "Refresh rates", the dated rates and 7-day series of the current query are
    /// fetched again on the next build (previous rows shown meanwhile).
    /// </summary>
    public void InvalidateFetches()
    {
        _dated.Invalidate();
        _week.Invalidate();
    }

    /// <summary>Rows of <paramref name="intent"/>; <paramref name="cachedRate"/>: today's rates from the shared cache.</summary>
    public IReadOnlyList<PaletteRow> Build(PaletteIntent intent, PaletteFavoritesState favorites, PaletteContext context, PaletteRateLookup cachedRate)
    {
        IReadOnlyList<PaletteRow> rows = FavoritesDated.AsOfOf(intent) is { } asOf
            ? BuildDated(intent, favorites, context, asOf)
            : WithWeekTrend(
                FavoritesAdjustment.Build(intent, favorites, context, cachedRate, _host.ReadAdjustment(), _host.Catalog), favorites, context);

        return FavoritesRowActions.Apply(rows, favorites, context);
    }

    /// <summary>E5: dated rows from memory, else from the fetch of this query (once), else "Loading rates…".</summary>
    private IReadOnlyList<PaletteRow> BuildDated(PaletteIntent intent, PaletteFavoritesState favorites, PaletteContext context, DateOnly asOf)
    {
        IReadOnlyList<PaletteRatePair> pairs = FavoritesDated.Pairs(intent, favorites);
        PaletteRateAcquirer acquirer = _host.Acquirer;

        PaletteRateSet? rates = acquirer.DatedPairsFromCache(pairs, asOf, requireAll: true);
        if (rates is null)
        {
            PaletteRateSet? fetched = _dated.Get(
                KeyOf(asOf, pairs),
                async ct => await acquirer.AcquireDatedPairsAsync(pairs, asOf, ct).ConfigureAwait(false),
                _redraw,
                out bool done);
            if (!done) return FavoritesDated.Pending(asOf, context);

            // Fetch over: what is known (a pair still missing shows "…", as on the undated page).
            rates = fetched ?? acquirer.DatedPairsFromCache(pairs, asOf, requireAll: false);
            if (rates is null) return FavoritesDated.Pending(asOf, context);
        }

        return FavoritesAdjustment.BuildDated(intent, favorites, context, rates, _host.ReadAdjustment(), _host.Catalog);
    }

    /// <summary>E1: 7-day tag on the favorite rows, series of the source of the view (fetched in the background).</summary>
    private IReadOnlyList<PaletteRow> WithWeekTrend(IReadOnlyList<PaletteRow> rows, PaletteFavoritesState favorites, PaletteContext context)
    {
        if (rows.FirstOrDefault(r => r.Kind == PaletteRowKind.Source)?.Icon is not { IsEmpty: false } source) return rows;
        CurrencyCode[] quotes = favorites.Favorites.Where(c => !c.IsEmpty && c != source).Distinct().ToArray();
        if (quotes.Length == 0) return rows;

        IHistoryService history = _host.Services.History;
        string key = string.Create(CultureInfo.InvariantCulture, $"{_host.Today:yyyy-MM-dd}|{source.Value}|{string.Join(',', quotes.Select(q => q.Value))}");
        IReadOnlyDictionary<string, RateSeries>? series = _week.Get(
            key,
            async ct => await history.GetSparklinesAsync(source, quotes, ct).ConfigureAwait(false),
            _redraw,
            out _);

        return series is null ? rows : FavoritesTrendComposer.Apply(rows, series, context);
    }

    private static string KeyOf(DateOnly asOf, IReadOnlyList<PaletteRatePair> pairs)
    {
        var key = new StringBuilder(asOf.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        foreach (PaletteRatePair pair in pairs) key.Append('|').Append(pair.From.Value).Append('>').Append(pair.To.Value);
        return key.ToString();
    }
}
