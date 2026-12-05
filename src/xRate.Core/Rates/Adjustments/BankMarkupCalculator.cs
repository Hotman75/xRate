using xRate.Core.Currencies;
using xRate.Core.Settings;

namespace xRate.Core.Rates.Adjustments;

/// <summary>
/// "Check your bank's fee": from what was really paid and received, the rate the bank applied, its markup over the
/// market rate and what it cost. Pure, no I/O.
/// <list type="bullet">
/// <item>bank rate = received / paid;</item>
/// <item>markup % = (market − bank) / market × 100 (negative: better than the market, shown as is);</item>
/// <item>cost = paid − received / market, in the paid currency.</item>
/// </list>
/// </summary>
public static class BankMarkupCalculator
{
    /// <summary>
    /// Markup of <paramref name="paid"/> <paramref name="paidCurrency"/> exchanged for <paramref name="received"/>
    /// <paramref name="receivedCurrency"/> against <paramref name="marketRate"/> (1 paid currency = … received currency);
    /// null when an amount or the rate is not finite and positive, a currency is empty, or both currencies are the same.
    /// </summary>
    public static BankMarkup? Compute(
        double paid, CurrencyCode paidCurrency, double received, CurrencyCode receivedCurrency, double marketRate)
    {
        if (!IsPositive(paid) || !IsPositive(received) || !IsPositive(marketRate)) return null;
        if (paidCurrency.IsEmpty || receivedCurrency.IsEmpty || paidCurrency == receivedCurrency) return null;

        double bankRate = received / paid;
        double markup = (marketRate - bankRate) / marketRate * 100;
        double cost = paid - received / marketRate;
        if (!double.IsFinite(bankRate) || !double.IsFinite(markup) || !double.IsFinite(cost)) return null;

        return new BankMarkup(paid, paidCurrency, received, receivedCurrency, bankRate, marketRate, markup, cost);
    }

    /// <summary>
    /// Fee matching <paramref name="markupPercent"/>: rounded to 0.1 (half away from zero), capped to
    /// <see cref="FeePreferences.MaxPercent"/>; null when not finite or not above 0 once rounded.
    /// </summary>
    public static double? SuggestedFee(double markupPercent)
    {
        if (!double.IsFinite(markupPercent)) return null;
        double rounded = Round(markupPercent);
        return rounded > 0 ? Math.Min(rounded, FeePreferences.MaxPercent) : null;
    }

    /// <summary><paramref name="percent"/> rounded to 0.1, half away from zero; 0 (never −0) when it rounds to zero.</summary>
    public static double Round(double percent)
    {
        if (!double.IsFinite(percent)) return 0;
        double rounded = Math.Round(percent, 1, MidpointRounding.AwayFromZero);
        return rounded == 0 ? 0 : rounded;
    }

    private static bool IsPositive(double value) => double.IsFinite(value) && value > 0;
}
