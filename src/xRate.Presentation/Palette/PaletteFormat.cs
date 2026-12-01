using System.Globalization;
using xRate.Core.Currencies;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.Palette;

/// <summary>
/// Display texts of the palette rows, numbers in the context culture with digit grouping and the v1 decimals
/// (v1 used the invariant culture with a space as group separator).
/// </summary>
internal static class PaletteFormat
{
    /// <summary>"92.13 EUR" / "92,13 EUR" (2 decimals, more below 1).</summary>
    public static string Money(double value, CurrencyCode code, CultureInfo culture) =>
        $"{AmountFormatter.Format(value, culture)} {code.Value}";

    /// <summary>"1 USD = 0.9117 EUR" (4 decimals, more below 1).</summary>
    public static string RateLine(CurrencyCode from, double rate, CurrencyCode to, CultureInfo culture) =>
        $"1 {from.Value} = {AmountFormatter.FormatRate(rate, culture)} {to.Value}";

    /// <summary>Inverse rate line "1 EUR = 1.0968 USD" of <paramref name="from"/> → <paramref name="to"/>; empty when the rate is not positive (v1).</summary>
    public static string InverseRateLine(CurrencyCode from, double rate, CurrencyCode to, CultureInfo culture) =>
        rate > 0 && double.IsFinite(rate) ? RateLine(to, 1.0 / rate, from, culture) : string.Empty;

    /// <summary>"100.00 USD = 91.17 EUR".</summary>
    public static string Equation(double amount, CurrencyCode from, double converted, CurrencyCode to, CultureInfo culture) =>
        $"{Money(amount, from, culture)} = {Money(converted, to, culture)}";

    /// <summary>Amount of the pending title, v1 default number format ("10.5", "1000000000000").</summary>
    public static string PlainAmount(double amount, CultureInfo culture) => amount.ToString(culture);

    /// <summary>
    /// Terms in the v1 pending format without the code of the last term, which the caller places itself:
    /// "100" for one term, "100 USD + 50" for "100 USD + 50 EUR" (sign of each following term).
    /// </summary>
    public static string TermsHead(IReadOnlyList<(double Amount, CurrencyCode Currency)> terms, CultureInfo culture)
    {
        var parts = new List<string>(terms.Count);
        for (int i = 0; i < terms.Count; i++)
        {
            (double amount, CurrencyCode currency) = terms[i];
            string number = i == 0
                ? PlainAmount(amount, culture)
                : $"{(amount < 0 ? "-" : "+")} {PlainAmount(Math.Abs(amount), culture)}";
            parts.Add(i == terms.Count - 1 ? number : $"{number} {currency.Value}");
        }
        return string.Join(' ', parts);
    }
}
