using xRate.Core.Settings;

namespace xRate.Core.History;

/// <summary>
/// Tolerant reading of <see cref="AppPreferences.ChartRange"/>: an extension built with an older
/// <see cref="HistoryRange"/> reading "ThreeMonths" or "Max" written by a newer app (or any unknown value) gets
/// <see cref="HistoryRange.Month"/> instead of failing the whole preferences.json. Written by name, as before.
/// </summary>
public sealed class HistoryRangeJsonConverter() : TolerantEnumJsonConverter<HistoryRange>(HistoryRange.Month);
