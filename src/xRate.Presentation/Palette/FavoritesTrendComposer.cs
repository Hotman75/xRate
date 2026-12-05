using xRate.Core.Charting;
using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Presentation.Palette.Details;

namespace xRate.Presentation.Palette;

/// <summary>
/// 7-day change of the favorites: adds the colored tag "▲ 1.24% 7d" (Up) / "▼ 0.37% 7d" (Down) to each favorite row whose 7-day series is
/// known (<see cref="IHistoryService.GetSparklinesAsync"/>, <see cref="TrendCalculator.ComputeWeek"/>, same rule as
/// the app). Applied by the extension after <see cref="FavoritesAdjustment"/>, so the favorites rows stay unchanged
/// without series. Pure, no I/O.
/// </summary>
public static class FavoritesTrendComposer
{
    /// <summary>Tag of a 7-day series ("+1.24% 7d"); null without series or with fewer than 2 valid points.</summary>
    public static string? WeekTag(RateSeries? series, PaletteContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (series?.Points is not { } points || TrendCalculator.ComputeWeek(points) is not { } trend) return null;
        return context.Texts.TagWeekChange(PaletteChangeFormat.Percent(trend.ChangePercent, context.Culture));
    }

    /// <summary>
    /// Colored tag of a 7-day series: "▲ 1.24% 7d" (Up), "▼ 2.00% 7d" (Down), "0.00% 7d" (Neutral); the arrow carries
    /// the direction. Null without series or with fewer than 2 valid points.
    /// </summary>
    public static PaletteTag? WeekChangeTag(RateSeries? series, PaletteContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (series?.Points is not { } points || TrendCalculator.ComputeWeek(points) is not { } trend) return null;
        string text = context.Texts.TagWeekChange(PaletteChangeFormat.ArrowPercent(trend.ChangePercent, trend.Direction, context.Culture));
        return new PaletteTag(text, PaletteDetailsComposer.ToneOf(trend.Direction));
    }

    /// <summary>
    /// <paramref name="rows"/> with the 7-day tag appended to the favorite rows that show a value (Enter copies a result)
    /// and whose code (<see cref="PaletteRow.Icon"/>) has a series from the source of the view (icon of the source row) in <paramref name="weekSeries"/> (keyed by uppercase
    /// quote code, as <see cref="IHistoryService.GetSparklinesAsync"/> returns them). Other rows are returned as is.
    /// </summary>
    public static IReadOnlyList<PaletteRow> Apply(
        IReadOnlyList<PaletteRow> rows, IReadOnlyDictionary<string, RateSeries> weekSeries, PaletteContext context)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(weekSeries);
        ArgumentNullException.ThrowIfNull(context);
        if (weekSeries.Count == 0) return rows;

        // Series of the source of the view ("250 gbp" shows GBP → favorites): a series of another base is ignored.
        CurrencyCode? source = rows.FirstOrDefault(r => r.Kind == PaletteRowKind.Source)?.Icon;
        if (source is null) return rows;

        var result = new List<PaletteRow>(rows.Count);
        foreach (PaletteRow row in rows)
        {
            if (row.Kind == PaletteRowKind.Favorite
                && row.Primary.Kind == PaletteActionKind.CopyText
                && row.Icon is { } code
                && weekSeries.TryGetValue(code.Value, out RateSeries? series)
                && series.Base == source
                && WeekChangeTag(series, context) is { } tag)
            {
                result.Add(row with { Tags = [.. row.Tags, tag] });
            }
            else
            {
                result.Add(row);
            }
        }
        return result;
    }
}
