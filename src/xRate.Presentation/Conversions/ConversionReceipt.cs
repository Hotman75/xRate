namespace xRate.Presentation.Conversions;

/// <summary>
/// Data of a conversion "receipt" (<see cref="ConversionReceiptFormatter"/>): what was converted, at which rate, from
/// which rates, with which fee, and when. UI-free and shared by the app and the Command Palette extension; build it
/// with <see cref="ConversionReceipts"/>. Immutable.
/// </summary>
/// <param name="Amount">Amount in <paramref name="Source"/> (sum of the terms).</param>
/// <param name="Source">Source currency code ("USD"); equal to <paramref name="Target"/> for mixed currencies.</param>
/// <param name="Result">Converted amount in <paramref name="Target"/>.</param>
/// <param name="Target">Target currency code ("EUR").</param>
public sealed record ConversionReceipt(double Amount, string Source, double Result, string Target)
{
    /// <summary>
    /// Typed expression shown instead of "amount source" for mixed currencies ("100 usd + 50 gbp"); null for a single
    /// source currency.
    /// </summary>
    public string? MixedExpression { get; init; }

    /// <summary>1 <see cref="Source"/> = rate × <see cref="Target"/> (fee or custom rate included); null when unknown or mixed.</summary>
    public double? Rate { get; init; }

    /// <summary>Date of the rates used (publication date of current rates, or the past date of a dated conversion); null when unknown.</summary>
    public DateOnly? RatesDate { get; init; }

    /// <summary>Name of the rates provider ("Frankfurter"); null or empty when unknown.</summary>
    public string? RatesSource { get; init; }

    /// <summary>Fee applied, in percent; null or 0 when none.</summary>
    public double? FeePercent { get; init; }

    /// <summary>True when a custom rate replaced the market rate.</summary>
    public bool UsesCustomRate { get; init; }

    /// <summary>Local date and time of the conversion (first line of the receipt); null to leave it out.</summary>
    public DateTimeOffset? IssuedAt { get; init; }

    /// <summary>True for mixed currencies ("100 usd + 50 gbp"): only the total in the target is known.</summary>
    public bool IsMixed => MixedExpression is not null;
}
