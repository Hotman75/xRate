using System.Globalization;
using xRate.Core.Charting;
using xRate.Core.History;

namespace xRate.Presentation.Formatting;

/// <summary>
/// Compare mode texts of the history chart (phase 11 §3.4): signed changes of the chips ("+1.20%"), labels of the
/// percent axis ("+2%", "0%") and start date of a late series ("Mar 2021").
/// </summary>
public static partial class ChartTextFormatter
{
    /// <summary>
    /// Signed change in percent, culture's percent pattern, <see cref="PercentDecimals"/> decimals ("+1.20%", "-0.35%");
    /// no sign when it rounds to zero ("0.00%"); empty when not finite.
    /// </summary>
    public static string SignedPercent(double percent, CultureInfo culture) => SignedPercent(percent, PercentDecimals, culture);

    /// <summary>Label of a percent axis tick with <paramref name="decimals"/> decimals ("+2%", "0%", "-1.5%").</summary>
    public static string AxisPercent(double percent, int decimals, CultureInfo culture) =>
        SignedPercent(percent, Math.Clamp(decimals, 0, 6), culture);

    /// <summary>Labels of the percent axis (<see cref="MultiChartLayout.ValueTicks"/>), the 0 tick flagged.</summary>
    public static IReadOnlyList<ChartValueLabel> PercentLabels(IReadOnlyList<ChartValueTick> ticks, int decimals, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(ticks);
        ArgumentNullException.ThrowIfNull(culture);
        var labels = new ChartValueLabel[ticks.Count];
        for (int i = 0; i < ticks.Count; i++)
        {
            double value = ticks[i].Value;
            labels[i] = new ChartValueLabel(AxisPercent(value, decimals, culture), ticks[i].Y, IsZero(value, decimals));
        }
        return labels;
    }

    /// <summary>Start of a late series for <c>IAppTexts.CompareSeriesFrom</c>: month and year ("Mar 2021").</summary>
    public static string SeriesStart(DateOnly date, CultureInfo culture) => HoverDate(date, HistoryRange.Max, culture);

    private static string SignedPercent(double percent, int decimals, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        if (!double.IsFinite(percent)) return string.Empty;
        string text = (Math.Abs(percent) / 100).ToString("P" + decimals.ToString(CultureInfo.InvariantCulture), culture);
        if (IsZero(percent, decimals)) return text;
        return (percent > 0 ? culture.NumberFormat.PositiveSign : culture.NumberFormat.NegativeSign) + text;
    }

    private static bool IsZero(double percent, int decimals) =>
        Math.Round(Math.Abs(percent), Math.Clamp(decimals, 0, 15), MidpointRounding.AwayFromZero) == 0;
}
