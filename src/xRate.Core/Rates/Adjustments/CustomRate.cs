using xRate.Core.Currencies;

namespace xRate.Core.Rates.Adjustments;

/// <summary>
/// Rate set by the user for one pair (phase 7b §2.1): "1 <paramref name="Base"/> = <paramref name="Rate"/> <paramref name="Quote"/>".
/// The inverse pair uses 1 / <paramref name="Rate"/>; no fee is added on top.
/// </summary>
/// <param name="Base">Base currency.</param>
/// <param name="Quote">Quote currency (different from <paramref name="Base"/>).</param>
/// <param name="Rate">Rate, finite and strictly positive.</param>
public sealed record CustomRate(CurrencyCode Base, CurrencyCode Quote, double Rate);
