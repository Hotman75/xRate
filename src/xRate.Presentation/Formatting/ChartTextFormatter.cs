using System.Globalization;
using xRate.Core.Charting;
using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Formatting;

/// <summary>
/// Texts of the history chart card, in the culture's format: pair ("EUR → USD"), current rate ("1,0969"),
/// change pill ("+0,40 %"), X axis labels by range (1W/1M/3M "12 nov.", 1Y "nov.", 5Y/Max "2025"),
/// hover bubble ("12 nov. · 1,0942") and accessible summary.
/// Rates use the same rules as <see cref="AmountFormatter.FormatRate"/> (4 decimals, ~4 significant digits below 1).
/// </summary>
public static partial class ChartTextFormatter
{
    /// <summary>Arrow between the two codes of the pair.</summary>
    public const string PairArrow = "→";

    /// <summary>Separator between the date and the rate in the hover bubble.</summary>
    public const string HoverSeparator = " · ";

    /// <summary>Decimals of the change pill ("+0,40 %").</summary>
    public const int PercentDecimals = 2;

    // TODO(T19, IAppTexts) : pas de gabarit localisé pour le résumé accessible ; les morceaux localisés
    // (nom du graphe, plage, variation) sont joints par ce séparateur.
    internal const string SummarySeparator = ", ";

    /// <summary>"EUR → USD".</summary>
    public static string Pair(CurrencyCode from, CurrencyCode to) => $"{from.Value} {PairArrow} {to.Value}";

    /// <summary>Current rate ("1,0969"); <see cref="AmountFormatter.Unknown"/> when unknown.</summary>
    public static string Rate(double? rate, CultureInfo culture) => AmountFormatter.FormatRate(rate, culture);

    /// <summary>
    /// Signed change over the range, culture's percent pattern ("+0,40 %", "-1,25 %", "0,00 %" when flat);
    /// empty when unknown.
    /// </summary>
    public static string TrendPill(Trend? trend, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        if (trend is not { } t || !double.IsFinite(t.ChangePercent)) return string.Empty;
        string percent = Percent(t.ChangePercent, culture);
        return t.Direction switch
        {
            TrendDirection.Up => culture.NumberFormat.PositiveSign + percent,
            TrendDirection.Down => culture.NumberFormat.NegativeSign + percent,
            _ => percent
        };
    }

    /// <summary>Change without sign ("0,40 %"), for <see cref="IAppTexts.ChangeAccessible"/>.</summary>
    public static string Percent(double changePercent, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        if (!double.IsFinite(changePercent)) return string.Empty;
        return (Math.Abs(changePercent) / 100).ToString("P" + PercentDecimals, culture);
    }

    /// <summary>
    /// X axis label: day and short month for 1W/1M/3M ("12 nov."), short month for 1Y ("nov."), year for 5Y and Max ("2025").
    /// </summary>
    public static string AxisDate(DateOnly date, HistoryRange range, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        string pattern = range switch
        {
            HistoryRange.Year => "MMM",
            HistoryRange.FiveYears or HistoryRange.Max => "yyyy",
            _ => ShortMonthDayPattern(culture)
        };
        return date.ToString(pattern, culture);
    }

    /// <summary>Labels of <paramref name="ticks"/> (from <see cref="ChartLayout.DateTicks"/>) for <paramref name="range"/>.</summary>
    public static IReadOnlyList<ChartAxisLabel> AxisLabels(IReadOnlyList<ChartDateTick> ticks, HistoryRange range, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(ticks);
        ArgumentNullException.ThrowIfNull(culture);
        var labels = new ChartAxisLabel[ticks.Count];
        for (int i = 0; i < ticks.Count; i++)
            labels[i] = new ChartAxisLabel(AxisDate(ticks[i].Date, range, culture), ticks[i].X);
        return labels;
    }

    /// <summary>
    /// Date of the hover bubble: "12 nov." for 1W/1M/3M, with the year for 1Y ("12 nov. 2025"),
    /// month and year for 5Y and Max (monthly points: "nov. 2025").
    /// </summary>
    public static string HoverDate(DateOnly date, HistoryRange range, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        string pattern = range switch
        {
            HistoryRange.Year => ShortLongDatePattern(culture),
            HistoryRange.FiveYears or HistoryRange.Max => Shorten(culture.DateTimeFormat.YearMonthPattern),
            _ => ShortMonthDayPattern(culture)
        };
        return date.ToString(pattern, culture);
    }

    /// <summary>Hover bubble "12 nov. · 1,0942"; empty without reading.</summary>
    public static string Hover(ChartHit? hit, HistoryRange range, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        if (hit is not { } h) return string.Empty;
        return HoverDate(h.Sample.Date, range, culture) + HoverSeparator + Rate(h.Sample.Rate, culture);
    }

    /// <summary>
    /// Accessible summary: "EUR to USD history chart, 1 month, 1.0969, up 0.40%"
    /// (rate omitted when unknown, change omitted without trend).
    /// </summary>
    public static string AccessibleSummary(
        IAppTexts texts, CurrencyCode from, CurrencyCode to, HistoryRange range, double? rate, Trend? trend, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(culture);
        var parts = new List<string>(4)
        {
            texts.HistoryChartName(from.Value, to.Value),
            texts.RangeAccessibleName(range)
        };
        if (rate is { } r && double.IsFinite(r)) parts.Add(Rate(r, culture));
        if (trend is { } t && double.IsFinite(t.ChangePercent))
            parts.Add(texts.ChangeAccessible(t.Direction, Percent(t.ChangePercent, culture)));
        return string.Join(SummarySeparator, parts);
    }

    /// <summary>Culture's month-day pattern with the abbreviated month ("d MMM", "MMM d", "M月d日").</summary>
    private static string ShortMonthDayPattern(CultureInfo culture) => Shorten(culture.DateTimeFormat.MonthDayPattern);

    /// <summary>Culture's long date pattern without the weekday and with the abbreviated month ("d MMM yyyy", "MMM d, yyyy").</summary>
    private static string ShortLongDatePattern(CultureInfo culture)
    {
        string pattern = culture.DateTimeFormat.LongDatePattern.Replace("dddd", string.Empty, StringComparison.Ordinal);
        pattern = pattern.Trim().TrimStart(',', ' ').TrimEnd(',', ' ');
        return Shorten(pattern);
    }

    private static string Shorten(string pattern) => pattern.Replace("MMMM", "MMM", StringComparison.Ordinal);
}
