using xRate.Core.Currencies;
using xRate.Core.History;

namespace xRate.Core.Board;

/// <summary>One row of the favorites list.</summary>
/// <param name="Currency">Favorite currency.</param>
/// <param name="Amount">Converted amount; null when the rate is unknown or the input is invalid.</param>
/// <param name="Rate">1 source = rate x favorite; null when unknown.</param>
/// <param name="ChangePercent7d">Change over 7 days, in percent (+1.5 = +1.5 %); null when unknown.</param>
/// <param name="Sparkline">7-day series; null when unavailable.</param>
public sealed record FavoriteQuote(
    CurrencyInfo Currency,
    double? Amount,
    double? Rate,
    double? ChangePercent7d,
    RateSeries? Sparkline);
