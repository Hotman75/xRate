using xRate.Core.Charting;
using xRate.Core.Currencies;
using xRate.Core.Export;
using xRate.Core.History;
using xRate.Presentation.Conversions;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.Palette.History;

/// <summary>
/// Rows of the history page of a pair: one row per <see cref="HistoryRange"/>, from the shortest to the
/// longest. Pure, no I/O.
/// </summary>
/// <remarks>
/// <para>The ranges come from <see cref="Enum.GetValues{TEnum}"/>, never from an exhaustive list: a value added by a
/// newer xRate.Core still gets a row (label "Since {date}"), and a value whose start date is unknown
/// (<see cref="HistoryRangeExtensions.From"/> throws) is skipped.</para>
/// <para>Row: title = range ("1 week"), subtitle "Low 1.0712 · High 1.0931 · Avg 1.0820", tag "+1.24%" (first to last
/// point); Enter copies the series as CSV (<see cref="SeriesCsvWriter"/>); menu: Open in xRate. A range still loading
/// reads "Loading history…", a range without data "History unavailable".</para>
/// </remarks>
public static class HistoryRowComposer
{
    /// <summary>Labels of the ranges known to this version; any other value reads "Since {date}".</summary>
    private static readonly Dictionary<HistoryRange, Func<IPaletteTexts, string>> KnownLabels = new()
    {
        [HistoryRange.Week] = t => t.RangeWeek,
        [HistoryRange.Month] = t => t.RangeMonth,
        [HistoryRange.ThreeMonths] = t => t.RangeThreeMonths,
        [HistoryRange.Year] = t => t.RangeYear,
        [HistoryRange.FiveYears] = t => t.RangeFiveYears,
        [HistoryRange.Max] = t => t.RangeMax,
    };

    /// <summary>
    /// Ranges of the page, shortest first (latest start date first); values whose start date is unknown are skipped.
    /// </summary>
    public static IReadOnlyList<HistoryRange> Ranges(DateOnly today)
    {
        var ranges = new List<(HistoryRange Range, DateOnly From)>();
        foreach (HistoryRange range in Enum.GetValues<HistoryRange>())
        {
            if (TryFrom(range, today) is { } from) ranges.Add((range, from));
        }
        return ranges
            .OrderByDescending(r => r.From)
            .ThenBy(r => (int)r.Range)
            .Select(r => r.Range)
            .ToList();
    }

    /// <summary>
    /// Rows of <paramref name="from"/> → <paramref name="to"/>. <paramref name="series"/>: series per range; a range
    /// absent from it is still loading, a null series has no data.
    /// </summary>
    public static IReadOnlyList<PaletteRow> Build(
        CurrencyCode from, CurrencyCode to, IReadOnlyDictionary<HistoryRange, RateSeries?> series, PaletteContext context, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(series);
        ArgumentNullException.ThrowIfNull(context);

        var rows = new List<PaletteRow>();
        foreach (HistoryRange range in Ranges(today))
        {
            string label = LabelOf(range, today, context);
            if (!series.TryGetValue(range, out RateSeries? data))
            {
                rows.Add(InfoRow(label, context.Texts.HistoryLoading, from, to, context));
            }
            else if (data is null || SeriesStatistics.Of(data.Points ?? []) is not { } stats)
            {
                rows.Add(InfoRow(label, context.Texts.HistoryUnavailable, from, to, context));
            }
            else
            {
                rows.Add(SeriesRow(label, data, stats, from, to, context));
            }
        }
        return rows;
    }

    /// <summary>Label of <paramref name="range"/>: known label, otherwise "Since {start date}".</summary>
    public static string LabelOf(HistoryRange range, DateOnly today, PaletteContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (KnownLabels.TryGetValue(range, out var label)) return label(context.Texts);
        return TryFrom(range, today) is { } start
            ? context.Texts.RangeSince(ConversionDateFormatter.LongDate(start, context.Culture))
            : range.ToString();
    }

    private static PaletteRow SeriesRow(
        string label, RateSeries series, SeriesStatistics stats, CurrencyCode from, CurrencyCode to, PaletteContext context)
    {
        IPaletteTexts texts = context.Texts;
        string subtitle = texts.HistoryStats(
            AmountFormatter.FormatRate(stats.Min.Rate, context.Culture),
            AmountFormatter.FormatRate(stats.Max.Rate, context.Culture),
            AmountFormatter.FormatRate(stats.Average, context.Culture));

        IReadOnlyList<string> tags = TrendCalculator.Compute(series.Points ?? []) is { } trend
            ? [texts.ChangePercent(PaletteChangeFormat.Percent(trend.ChangePercent, context.Culture))]
            : [];

        return new PaletteRow(
            PaletteRowKind.History,
            label,
            subtitle,
            null,
            PaletteActions.Copy(texts.CopyAsCsv, SeriesCsvWriter.Write(series)),
            Menu(from, to, texts),
            PaletteTag.From(tags));
    }

    private static PaletteRow InfoRow(string label, string subtitle, CurrencyCode from, CurrencyCode to, PaletteContext context) =>
        new(PaletteRowKind.History, label, subtitle, null, PaletteActions.None, Menu(from, to, context.Texts), []);

    private static List<PaletteAction> Menu(CurrencyCode from, CurrencyCode to, IPaletteTexts texts)
    {
        var menu = new List<PaletteAction>(1);
        PaletteActions.AddIf(menu, PaletteActions.OpenPair(texts, from, to));
        return menu;
    }

    private static DateOnly? TryFrom(HistoryRange range, DateOnly today)
    {
        try
        {
            return range.From(today);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null; // value unknown to this xRate.Core: no start date, no row
        }
    }
}
