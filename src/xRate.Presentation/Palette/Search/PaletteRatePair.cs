using xRate.Core.Currencies;

namespace xRate.Presentation.Palette.Search;

/// <summary>A rate needed by a query: 1 <paramref name="From"/> in <paramref name="To"/> (term currency → target).</summary>
public readonly record struct PaletteRatePair(CurrencyCode From, CurrencyCode To);
