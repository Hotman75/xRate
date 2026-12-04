using xRate.Core.Currencies;

namespace xRate.Presentation.Abstractions;

/// <summary>Default pair of settings.json v1 (<c>DefaultFrom</c> → <c>DefaultTo</c>), shared with the v1 extension.</summary>
/// <param name="From">Default source currency.</param>
/// <param name="To">Default target currency.</param>
public readonly record struct DefaultPair(CurrencyCode From, CurrencyCode To);
