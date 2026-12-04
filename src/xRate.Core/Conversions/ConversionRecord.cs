namespace xRate.Core.Conversions;

/// <summary>One entry of the conversion history (phase 7b §2.5, conversions.json, app only).</summary>
/// <param name="AtUtc">When the conversion was recorded.</param>
/// <param name="Expression">Text typed ("100", "100 usd to eur"), reloaded on click.</param>
/// <param name="From">Source currency code.</param>
/// <param name="To">Target currency code.</param>
/// <param name="Amount">Amount in <paramref name="From"/>.</param>
/// <param name="Result">Amount in <paramref name="To"/>.</param>
/// <param name="Rate">Rate used (fee or custom rate included).</param>
/// <param name="AsOf">Date of the rates for a dated conversion; null = current rates.</param>
/// <param name="FeePercent">Fee applied; null = none.</param>
/// <param name="Origin">Where the conversion comes from.</param>
public sealed record ConversionRecord(
    DateTimeOffset AtUtc,
    string Expression,
    string From,
    string To,
    double Amount,
    double Result,
    double Rate,
    DateOnly? AsOf,
    double? FeePercent,
    ConversionOrigin Origin)
{
    /// <summary>True when <paramref name="other"/> is the same conversion, whatever its time (consecutive duplicate).</summary>
    public bool IsSameConversion(ConversionRecord? other) =>
        other is not null && this with { AtUtc = default } == other with { AtUtc = default };
}
