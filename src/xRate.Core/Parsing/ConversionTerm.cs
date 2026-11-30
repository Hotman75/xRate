using xRate.Core.Currencies;

namespace xRate.Core.Parsing;

/// <summary>One term of a query: signed amount and its currency ("100 usd", "- 50 eur", "$20").</summary>
/// <param name="Amount">Evaluated amount (expressions allowed: "10+5%"), negative for a subtracted term.</param>
/// <param name="Currency">Currency of the term; null = not specified (use the default source).</param>
public sealed record ConversionTerm(double Amount, CurrencyCode? Currency);
