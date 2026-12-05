using xRate.Core.History;

namespace xRate.Presentation.Text.Resources;

/// <summary>History chart, ranges, statistics, CSV export, zoom and Compare mode.</summary>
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

    public string ChartWindowChange(string percent, int days) =>
        Text.Format(nameof(ChartWindowChange), () => _english.ChartWindowChange(percent, days), percent, Number(days));

    public string ChartWindowChangeAccessible(string change, int days) =>
        Text.Format(nameof(ChartWindowChangeAccessible), () => _english.ChartWindowChangeAccessible(change, days), change, Number(days));

    public string Saved => Text.Get(nameof(Saved), _english.Saved);

    public string ChartResetZoom => Text.Get(nameof(ChartResetZoom), _english.ChartResetZoom);

    public string ChartZoomShowing(string fromDate, string toDate) =>
        Text.Format(nameof(ChartZoomShowing), () => _english.ChartZoomShowing(fromDate, toDate), fromDate, toDate);

    public string ChartZoomReset => Text.Get(nameof(ChartZoomReset), _english.ChartZoomReset);

    public string ChartCompare => Text.Get(nameof(ChartCompare), _english.ChartCompare);

    public string CompareSeriesFrom(string startDate) =>
        Text.Format(nameof(CompareSeriesFrom), () => _english.CompareSeriesFrom(startDate), startDate);

    public string CompareSeriesUnavailable => Text.Get(nameof(CompareSeriesUnavailable), _english.CompareSeriesUnavailable);

    public string CompareLimitHint(int max) =>
        Text.Format(nameof(CompareLimitHint), () => _english.CompareLimitHint(max), Number(max));

    public string CompareLastCurveHint => Text.Get(nameof(CompareLastCurveHint), _english.CompareLastCurveHint);

    /// <summary>Key of a range segment label; null for an unknown value (the fallback decides; English throws).</summary>
    private static string? ShortLabelKey(HistoryRange range) => range switch
    {
        HistoryRange.Week => "RangeShortLabel_Week",
        HistoryRange.Month => "RangeShortLabel_Month",
        HistoryRange.ThreeMonths => "RangeShortLabel_ThreeMonths",
        HistoryRange.Year => "RangeShortLabel_Year",
        HistoryRange.FiveYears => "RangeShortLabel_FiveYears",
        HistoryRange.Max => "RangeShortLabel_Max",
        _ => null,
    };

    /// <summary>Key of a range accessible name; null for an unknown value.</summary>
    private static string? AccessibleNameKey(HistoryRange range) => range switch
    {
        HistoryRange.Week => "RangeAccessibleName_Week",
        HistoryRange.Month => "RangeAccessibleName_Month",
        HistoryRange.ThreeMonths => "RangeAccessibleName_ThreeMonths",
        HistoryRange.Year => "RangeAccessibleName_Year",
        HistoryRange.FiveYears => "RangeAccessibleName_FiveYears",
        HistoryRange.Max => "RangeAccessibleName_Max",
        _ => null,
    };
}
