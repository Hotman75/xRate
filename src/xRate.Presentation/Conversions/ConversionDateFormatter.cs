using System.Globalization;
using xRate.Core.History;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.Conversions;

/// <summary>
/// Dates shown with conversions (phase 7b): "Mar 1, 2024" for a past date ("Rates of …", "No rate for BTC on …"),
/// "Dec 1" for the date of the rates ("Rate 0.9241 · Dec 1"). Same patterns as the chart (<see cref="ChartTextFormatter"/>).
/// </summary>
public static class ConversionDateFormatter
{
    /// <summary>Day, abbreviated month and year in the culture's order ("Mar 1, 2024", "1 mars 2024").</summary>
    public static string LongDate(DateOnly date, CultureInfo culture) => ChartTextFormatter.HoverDate(date, HistoryRange.Year, culture);

    /// <summary>Day and abbreviated month ("Dec 1", "1 déc.").</summary>
    public static string ShortDate(DateOnly date, CultureInfo culture) => ChartTextFormatter.HoverDate(date, HistoryRange.Week, culture);
}
