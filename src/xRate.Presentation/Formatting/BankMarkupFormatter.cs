using System.Globalization;
using xRate.Core.Rates.Adjustments;

namespace xRate.Presentation.Formatting;

/// <summary>Number texts of a <see cref="BankMarkup"/>, shared by the palette and the app ("1.1", "1.24 EUR").</summary>
public static class BankMarkupFormatter
{
    /// <summary>Markup rounded to 0.1, without sign ("1.1", "0.3"; culture decimal separator).</summary>
    public static string Percent(BankMarkup markup, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(markup);
        return Math.Abs(markup.RoundedPercent).ToString("0.0", culture ?? CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Cost without sign, with the paid currency, to the cent ("1.24 EUR", "0.29 EUR"; no extra decimals below 1:
    /// a sum of money, not a rate).
    /// </summary>
    public static string Cost(BankMarkup markup, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(markup);
        double cost = Math.Round(Math.Abs(markup.Cost), 2, MidpointRounding.AwayFromZero);
        return $"{cost.ToString("N2", culture ?? CultureInfo.InvariantCulture)} {markup.PaidCurrency.Value}";
    }

    /// <summary>"1 EUR = 1.0714 USD" (bank rate).</summary>
    public static string BankRateLine(BankMarkup markup, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(markup);
        return $"1 {markup.PaidCurrency.Value} = {AmountFormatter.FormatRate(markup.BankRate, culture)} {markup.ReceivedCurrency.Value}";
    }

    /// <summary>Market rate alone ("1.0834").</summary>
    public static string MarketRate(BankMarkup markup, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(markup);
        return AmountFormatter.FormatRate(markup.MarketRate, culture);
    }
}
