using xRate.Core.Currencies;

namespace xRate.Presentation.Palette;

/// <summary>
/// One term of a computation: <paramref name="Amount"/> in <paramref name="Currency"/>, its rate to the target
/// and converted value (null when the rate is missing).
/// </summary>
public sealed record PaletteLine(double Amount, CurrencyCode Currency, double? Rate, double? Converted);
