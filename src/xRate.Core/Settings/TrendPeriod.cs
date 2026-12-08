namespace xRate.Core.Settings;

/// <summary>
/// Period of the favorites' sparkline and change percentage (Settings, "Trend period"). Stored by name in
/// preferences.json: new members go at the END only, and an unknown name reads as <see cref="Week"/>
/// (<see cref="TrendPeriodJsonConverter"/>). The Command Palette extension always shows one week.
/// </summary>
public enum TrendPeriod
{
    /// <summary>1 week (default).</summary>
    Week,

    /// <summary>1 month.</summary>
    Month,

    /// <summary>3 months.</summary>
    ThreeMonths,

    /// <summary>1 year.</summary>
    Year
}
