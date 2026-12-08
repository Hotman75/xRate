namespace xRate.Core.Settings;

/// <summary>
/// Tolerant reading of <see cref="AppPreferences.TrendPeriod"/>: an unknown name (later version, hand edit) reads as
/// <see cref="TrendPeriod.Week"/> instead of failing the whole preferences.json. Written by name.
/// </summary>
public sealed class TrendPeriodJsonConverter() : TolerantEnumJsonConverter<TrendPeriod>(TrendPeriod.Week);
