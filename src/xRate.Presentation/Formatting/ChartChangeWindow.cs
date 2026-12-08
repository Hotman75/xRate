using System.Globalization;
using xRate.Core.Charting;
using xRate.Core.History;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Formatting;

/// <summary>
/// Compact change pill of the chart legend ("▲ 0.42 % 7d"): change over the last <see cref="Days"/> days computed by
/// <see cref="RateWindowStatistics"/> (same rule as the palette Details pane and the favorites). The arrow and color
/// follow <see cref="Direction"/>; the text carries the percent without sign.
/// </summary>
/// <param name="Days">Length of the window (7, 30).</param>
/// <param name="Direction">Up / Down, Flat within the tolerance of <see cref="TrendCalculator"/>.</param>
/// <param name="Text">"0.42 % 7d".</param>
/// <param name="AccessibleName">"up 0.42 % over the last 7 days".</param>
public sealed record ChartChangeWindow(int Days, TrendDirection Direction, string Text, string AccessibleName)
{
    /// <summary>Short window of the chart legend ("7d").</summary>
    public const int WeekDays = 7;

    /// <summary>Long window of the chart legend ("30d").</summary>
    public const int MonthDays = 30;

    /// <summary>
    /// Pill of the last <paramref name="days"/> days of <paramref name="points"/>; null without a change, or when the
    /// series does not reach back to the start of the window (a shorter change would be mislabeled).
    /// </summary>
    public static ChartChangeWindow? Of(IReadOnlyList<RatePoint> points, int days, IAppTexts texts, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(points);
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(culture);

        if (RateWindowStatistics.Of(points, days)?.Change is not { } change) return null;
        if (!double.IsFinite(change.ChangePercent) || change.From.Date > change.To.Date.AddDays(-days)) return null;

        string percent = ChartTextFormatter.Percent(change.ChangePercent, culture);
        return new ChartChangeWindow(
            days,
            change.Direction,
            texts.ChartWindowChange(percent, days),
            texts.ChartWindowChangeAccessible(texts.ChangeAccessible(change.Direction, percent), days));
    }
}
