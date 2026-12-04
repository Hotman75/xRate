using System.Globalization;

namespace xRate.Presentation.Formatting;

/// <summary>
/// Zoom texts of the history chart (phase 11 §3.3): dates of the window announced after a zoom
/// ("Showing 12 Nov to 3 Dec 2026") and bubble of the selection band ("12 Nov – 3 Dec").
/// </summary>
public static partial class ChartTextFormatter
{
    /// <summary>Separator of the selection band bubble ("12 Nov – 3 Dec").</summary>
    public const string SpanSeparator = " – ";

    /// <summary>
    /// Dates of a zoom window for <c>IAppTexts.ChartZoomShowing</c>: the last date always with its year
    /// ("3 Dec 2026"), the first one with its year only when it differs ("12 Nov" / "12 Nov 2025").
    /// </summary>
    public static (string From, string To) ZoomDates(DateOnly from, DateOnly to, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        if (from > to) (from, to) = (to, from);
        string toText = to.ToString(ShortLongDatePattern(culture), culture);
        string fromText = from.Year == to.Year
            ? from.ToString(ShortMonthDayPattern(culture), culture)
            : from.ToString(ShortLongDatePattern(culture), culture);
        return (fromText, toText);
    }

    /// <summary>
    /// Bubble of the selection band, dates in any order: "12 Nov – 3 Dec" within one year,
    /// "12 Nov 2025 – 3 Jan 2026" across years.
    /// </summary>
    public static string SelectionSpan(DateOnly a, DateOnly b, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        var (from, to) = a <= b ? (a, b) : (b, a);
        string pattern = from.Year == to.Year ? ShortMonthDayPattern(culture) : ShortLongDatePattern(culture);
        return from.ToString(pattern, culture) + SpanSeparator + to.ToString(pattern, culture);
    }
}
