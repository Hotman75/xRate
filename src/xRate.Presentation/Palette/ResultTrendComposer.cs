using xRate.Core.Currencies;
using xRate.Core.History;

namespace xRate.Presentation.Palette;

/// <summary>
/// 7-day change tag ("▲ 0.42% 7d" Up / "▼ 0.18% 7d" Down, <see cref="FavoritesTrendComposer.WeekChangeTag"/>) on the
/// result rows of the main page: the single-pair result row and each row of a multi-target result ("250 eur to usd,
/// gbp, jpy"). Only current rows of the "Conversions" section with a Details pair qualify: dated results, multi-term
/// totals and other readings are left as they are. The extension fetches the series in the background
/// (<see cref="SeriesRequest"/>) and shows the rows without tag meanwhile. Pure, no I/O.
/// </summary>
public static class ResultTrendComposer
{
    /// <summary>
    /// Base and quotes whose 7-day series <paramref name="rows"/> need: the source of the first eligible row and the
    /// targets of the eligible rows from that source (distinct, in order); null when no row qualifies.
    /// </summary>
    public static (CurrencyCode Source, IReadOnlyList<CurrencyCode> Quotes)? SeriesRequest(IReadOnlyList<PaletteRow> rows, PaletteContext context)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(context);

        CurrencyCode? source = null;
        var quotes = new List<CurrencyCode>();
        foreach (PaletteRow row in rows)
        {
            if (!IsEligible(row, context)) continue;
            CurrencyCode from = row.Details!.From;
            CurrencyCode to = row.Details.To;
            source ??= from;
            if (from == source && !quotes.Contains(to)) quotes.Add(to);
        }
        return source is { } s && quotes.Count > 0 ? (s, quotes) : null;
    }

    /// <summary>
    /// <paramref name="rows"/> with the 7-day tag appended to each eligible row whose pair has a series in
    /// <paramref name="weekSeries"/> (keyed by uppercase quote code, base = source of the row). Other rows unchanged.
    /// </summary>
    public static IReadOnlyList<PaletteRow> Apply(
        IReadOnlyList<PaletteRow> rows, IReadOnlyDictionary<string, RateSeries> weekSeries, PaletteContext context)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(weekSeries);
        ArgumentNullException.ThrowIfNull(context);
        if (weekSeries.Count == 0) return rows;

        var result = new List<PaletteRow>(rows.Count);
        foreach (PaletteRow row in rows)
        {
            if (IsEligible(row, context)
                && weekSeries.TryGetValue(row.Details!.To.Value, out RateSeries? series)
                && series.Base == row.Details.From
                && FavoritesTrendComposer.WeekChangeTag(series, context) is { } tag)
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

    /// <summary>Converted row of the "Conversions" section with a current (undated) pair of two different currencies.</summary>
    private static bool IsEligible(PaletteRow row, PaletteContext context) =>
        row.Kind == PaletteRowKind.Result
        && row.Details is { AsOf: null } seed
        && !seed.From.IsEmpty
        && !seed.To.IsEmpty
        && seed.From != seed.To
        && string.Equals(row.Section, context.Texts.SectionConversions, StringComparison.Ordinal);
}
