namespace xRate.Core.History;

/// <summary>
/// Range of the history chart (1W / 1M / 3M / 1Y / 5Y / Max). Stored by name in preferences.json: new members go
/// at the END only (phase 11: <see cref="ThreeMonths"/>, <see cref="Max"/>), and an unknown name reads as
/// <see cref="Month"/> (<see cref="HistoryRangeJsonConverter"/>). Display order: <see cref="HistoryRangeLadder.Steps"/>.
/// </summary>
public enum HistoryRange
{
    Week,
    Month,
    Year,
    FiveYears,
    ThreeMonths,
    Max
}
