using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Settings;

namespace xRate.Core.Board;

/// <summary>One row of the favorites list.</summary>
/// <param name="Currency">Favorite currency.</param>
/// <param name="Amount">Converted amount; null when the rate is unknown or the input is invalid.</param>
/// <param name="Rate">1 source = rate x favorite (after fees and custom rates); null when unknown.</param>
/// <param name="ChangePercent7d">
/// Change over <see cref="FavoriteQuote.ChangePeriod"/> (7 days by default), in percent (+1.5 = +1.5 %); null when unknown.
/// </param>
/// <param name="Sparkline">Series of <see cref="FavoriteQuote.ChangePeriod"/> (7 days by default); null when unavailable.</param>
public sealed record FavoriteQuote(
    CurrencyInfo Currency,
    double? Amount,
    double? Rate,
    double? ChangePercent7d,
    RateSeries? Sparkline)
{
    /// <summary>
    /// Market rate (1 source = rate x favorite) before fees and custom rates; null when unknown.
    /// Equals <see cref="Rate"/> when the builder got no separate market lookup.
    /// Used where the market must be shown (chart header, alert editor), never the adjusted rate.
    /// </summary>
    public double? MarketRate { get; init; } = Rate;

    /// <summary>
    /// True for a temporary (session-only, non-favorite) currency shown at the top of the list for a spontaneous
    /// look-up. Never persisted.
    /// </summary>
    public bool IsTemporary { get; init; }

    /// <summary>Period of <see cref="ChangePercent7d"/> and <see cref="Sparkline"/> (Settings, "Trend period").</summary>
    public TrendPeriod ChangePeriod { get; init; } = TrendPeriod.Week;
}
