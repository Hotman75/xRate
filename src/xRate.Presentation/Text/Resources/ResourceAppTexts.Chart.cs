using xRate.Core.History;

namespace xRate.Presentation.Text.Resources;

/// <summary>History chart, ranges, statistics and CSV export (phases 3 and 7b).</summary>
public sealed partial class ResourceAppTexts
{
    public string HistoryChartName(string fromCode, string toCode) =>
        Text.Format(nameof(HistoryChartName), () => _english.HistoryChartName(fromCode, toCode), fromCode, toCode);

    public string RangeShortLabel(HistoryRange range) => ShortLabelKey(range) is { } key
        ? Text.Get(key, _english.RangeShortLabel(range))
        : _english.RangeShortLabel(range);

    public string RangeAccessibleName(HistoryRange range) => AccessibleNameKey(range) is { } key
        ? Text.Get(key, _english.RangeAccessibleName(range))
        : _english.RangeAccessibleName(range);

    public string ShowChart => Text.Get(nameof(ShowChart), _english.ShowChart);

    public string HideChart => Text.Get(nameof(HideChart), _english.HideChart);

    public string HistoryUnavailable => Text.Get(nameof(HistoryUnavailable), _english.HistoryUnavailable);

    public string ChartCustomRange => Text.Get(nameof(ChartCustomRange), _english.ChartCustomRange);

    public string ChartFrom => Text.Get(nameof(ChartFrom), _english.ChartFrom);

    public string ChartTo => Text.Get(nameof(ChartTo), _english.ChartTo);

    public string ChartApply => Text.Get(nameof(ChartApply), _english.ChartApply);

    public string ChartLow => Text.Get(nameof(ChartLow), _english.ChartLow);

    public string ChartHigh => Text.Get(nameof(ChartHigh), _english.ChartHigh);

    public string ChartAverage => Text.Get(nameof(ChartAverage), _english.ChartAverage);

    public string ExportCsv => Text.Get(nameof(ExportCsv), _english.ExportCsv);

    public string Saved => Text.Get(nameof(Saved), _english.Saved);

    /// <summary>Key of a range segment label; null for an unknown value (the fallback decides; English throws).</summary>
    private static string? ShortLabelKey(HistoryRange range) => range switch
    {
        HistoryRange.Week => "RangeShortLabel_Week",
        HistoryRange.Month => "RangeShortLabel_Month",
        HistoryRange.Year => "RangeShortLabel_Year",
        HistoryRange.FiveYears => "RangeShortLabel_FiveYears",
        _ => null,
    };

    /// <summary>Key of a range accessible name; null for an unknown value.</summary>
    private static string? AccessibleNameKey(HistoryRange range) => range switch
    {
        HistoryRange.Week => "RangeAccessibleName_Week",
        HistoryRange.Month => "RangeAccessibleName_Month",
        HistoryRange.Year => "RangeAccessibleName_Year",
        HistoryRange.FiveYears => "RangeAccessibleName_FiveYears",
        _ => null,
    };
}
