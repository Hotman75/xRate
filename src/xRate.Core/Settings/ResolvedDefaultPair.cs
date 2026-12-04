using xRate.Core.Currencies;

namespace xRate.Core.Settings;

/// <summary>Default conversion pair of the Command Palette extension and the layer it came from.</summary>
/// <param name="Source">Currency of an amount typed without currency ("100").</param>
/// <param name="Target">Currency of a query without target ("100 eur"); never equal to <paramref name="Source"/>.</param>
/// <param name="Origin">Layer that supplied the pair.</param>
public readonly record struct ResolvedDefaultPair(CurrencyCode Source, CurrencyCode Target, DefaultPairOrigin Origin);
