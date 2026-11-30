using xRate.Core.History;

namespace xRate.Core.Charting;

/// <summary>Change between two points of a series.</summary>
/// <param name="From">Reference point (older).</param>
/// <param name="To">Latest point.</param>
/// <param name="Change">Absolute change (To - From).</param>
/// <param name="ChangePercent">Change in percent (+1.5 = +1.5 %).</param>
/// <param name="Direction">Up / Down, or Flat when within the tolerance.</param>
public readonly record struct Trend(RatePoint From, RatePoint To, double Change, double ChangePercent, TrendDirection Direction);
