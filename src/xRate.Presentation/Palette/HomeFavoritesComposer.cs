using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Presentation.Palette.Details;

namespace xRate.Presentation.Palette;

/// <summary>
/// "Favorites" section of the main page home view: one row per favorite pair, default source → each favorite
/// currency ("1 EUR = 1.0834 USD" / "Euro to US dollar", target flag, 7-day tag when its series is known, Details
/// pane of the pair). Replaces the default pair rate row of <see cref="ConversionRowComposer.Home"/>; without any
/// favorite pair the home rows stay as they are. Pure, no I/O.
/// </summary>
public static class HomeFavoritesComposer
{
    /// <summary>Most favorite pairs shown on the home view.</summary>
    public const int MaxRows = 5;

    /// <summary>
    /// Targets of the home favorite rows: <paramref name="favorites"/> in order, without <paramref name="source"/>,
    /// empty codes and duplicates, at most <see cref="MaxRows"/>.
    /// </summary>
    public static IReadOnlyList<CurrencyCode> Targets(CurrencyCode source, IReadOnlyList<CurrencyCode> favorites)
    {
        ArgumentNullException.ThrowIfNull(favorites);
        var targets = new List<CurrencyCode>(Math.Min(favorites.Count, MaxRows));
        foreach (CurrencyCode code in favorites)
        {
            if (code.IsEmpty || code == source || targets.Contains(code)) continue;
            targets.Add(code);
            if (targets.Count == MaxRows) break;
        }
        return targets;
    }

    /// <summary>
    /// Rows of the pairs <see cref="PaletteContext.DefaultSource"/> → each of <paramref name="targets"/>.
    /// </summary>
    /// <param name="context">Culture, texts and default source.</param>
    /// <param name="targets">Targets of <see cref="Targets"/>.</param>
    /// <param name="rateOf">Rate of 1 source in a target, null while unknown ("1 EUR = ... USD" placeholder).</param>
    /// <param name="weekSeries">7-day series by uppercase quote code (<see cref="IHistoryService.GetSparklinesAsync"/>); null = none yet.</param>
    /// <param name="catalog">Currency names of the subtitle; null = built-in names.</param>
    public static IReadOnlyList<PaletteRow> Rows(
        PaletteContext context,
        IReadOnlyList<CurrencyCode> targets,
        Func<CurrencyCode, double?> rateOf,
        IReadOnlyDictionary<string, RateSeries>? weekSeries,
        ICurrencyCatalog? catalog)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(rateOf);
        CurrencyCode from = context.DefaultSource;
        if (from.IsEmpty) return [];

        var rows = new List<PaletteRow>(targets.Count);
        foreach (CurrencyCode to in targets)
        {
            if (to.IsEmpty || to == from) continue;
            string names = context.Texts.PairNames(
                PaletteCurrencyNames.NameOf(from, catalog) ?? from.Value, PaletteCurrencyNames.NameOf(to, catalog) ?? to.Value);

            if (rateOf(to) is { } rate && double.IsFinite(rate) && rate > 0)
            {
                PaletteTag? trend = weekSeries is not null
                    && weekSeries.TryGetValue(to.Value, out RateSeries? series)
                    && series.Base == from
                    ? FavoritesTrendComposer.WeekChangeTag(series, context)
                    : null;

                // Same actions as the former default pair row (Copy Rate…); sync badges once, on the first row.
                rows.Add(ConversionRowComposer.RateRow(from, rate, to, context) with
                {
                    Subtitle = names,
                    Icon = to,
                    Tags = trend is null ? [] : [trend],
                    WithSyncInfo = rows.Count == 0,
                    Details = new PaletteDetailsSeed(from, to, 1, rate),
                });
            }
            else
            {
                rows.Add(new PaletteRow(
                    PaletteRowKind.Rate, $"1 {from.Value} = ... {to.Value}", names, to, PaletteActions.None,
                    PaletteActions.V1Menu(context.Texts, withRefresh: true), []));
            }
        }
        return rows;
    }

    /// <summary>
    /// <paramref name="home"/> (rows of <see cref="ConversionRowComposer.Home"/>) with its rate row replaced by
    /// <paramref name="favoriteRows"/>; <paramref name="home"/> itself when there is no favorite row.
    /// </summary>
    public static IReadOnlyList<PaletteRow> Apply(IReadOnlyList<PaletteRow> home, IReadOnlyList<PaletteRow> favoriteRows)
    {
        ArgumentNullException.ThrowIfNull(home);
        ArgumentNullException.ThrowIfNull(favoriteRows);
        if (favoriteRows.Count == 0) return home;

        var rows = new List<PaletteRow>(home.Count + favoriteRows.Count);
        bool replaced = false;
        foreach (PaletteRow row in home)
        {
            if (row.Kind == PaletteRowKind.Rate)
            {
                if (!replaced) rows.AddRange(favoriteRows);
                replaced = true;
                continue;
            }
            rows.Add(row);
        }
        return replaced ? rows : home;
    }
}
