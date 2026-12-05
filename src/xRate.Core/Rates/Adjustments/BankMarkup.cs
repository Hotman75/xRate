using xRate.Core.Currencies;

namespace xRate.Core.Rates.Adjustments;

/// <summary>
/// Markup of a real exchange, computed by <see cref="BankMarkupCalculator.Compute"/>: what was paid and received, the
/// rate the bank applied, the market rate and how far apart they are.
/// </summary>
/// <param name="Paid">Amount paid (&gt; 0) in <paramref name="PaidCurrency"/>.</param>
/// <param name="PaidCurrency">Currency paid.</param>
/// <param name="Received">Amount received (&gt; 0) in <paramref name="ReceivedCurrency"/>.</param>
/// <param name="ReceivedCurrency">Currency received.</param>
/// <param name="BankRate">Rate applied by the bank: 1 <paramref name="PaidCurrency"/> = received / paid <paramref name="ReceivedCurrency"/>.</param>
/// <param name="MarketRate">Market rate of the same pair (1 <paramref name="PaidCurrency"/> = … <paramref name="ReceivedCurrency"/>).</param>
/// <param name="MarkupPercent">
/// (market − bank) / market × 100: positive when the bank rate is worse than the market, negative when it is better.
/// Same meaning as <see cref="RateAdjustment.FeePercent"/> (bank rate = market × (1 − markup / 100)).
/// </param>
/// <param name="Cost">
/// paid − received / market, in <paramref name="PaidCurrency"/>: what the markup cost (negative when the bank gave more
/// than the market rate).
/// </param>
public sealed record BankMarkup(
    double Paid,
    CurrencyCode PaidCurrency,
    double Received,
    CurrencyCode ReceivedCurrency,
    double BankRate,
    double MarketRate,
    double MarkupPercent,
    double Cost)
{
    /// <summary>Markup rounded to 0.1 (the precision shown and applied as a fee); 0 when it rounds to zero.</summary>
    public double RoundedPercent => BankMarkupCalculator.Round(MarkupPercent);

    /// <summary>
    /// Fee to apply for this markup (<see cref="BankMarkupCalculator.SuggestedFee"/>): rounded to 0.1, capped to
    /// <see cref="Settings.FeePreferences.MaxPercent"/>; null when the bank was not worse than the market.
    /// </summary>
    public double? SuggestedFeePercent => BankMarkupCalculator.SuggestedFee(MarkupPercent);
}
