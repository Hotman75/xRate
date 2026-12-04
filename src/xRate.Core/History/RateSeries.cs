using xRate.Core.Currencies;

namespace xRate.Core.History;

/// <summary>Time series of one pair, sorted by date.</summary>
/// <param name="Base">Base currency.</param>
/// <param name="Quote">Quote currency.</param>
/// <param name="Points">Points sorted by ascending date.</param>
/// <param name="IsStale">True when served from an outdated cache (refresh failed).</param>
public sealed record RateSeries(CurrencyCode Base, CurrencyCode Quote, IReadOnlyList<RatePoint> Points, bool IsStale);
