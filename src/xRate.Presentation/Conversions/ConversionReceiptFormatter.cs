using System.Globalization;
using xRate.Presentation.Formatting;
using xRate.Presentation.Palette;

namespace xRate.Presentation.Conversions;

/// <summary>
/// Text of a conversion receipt, to copy and paste in an expense report or a message:
/// <code>
/// December 5, 2026, 2:30 PM
/// 100.00 USD = 92.41 EUR
/// 1 USD = 0.9241 EUR · incl. 2.5% fee
/// Rates of December 4, 2026 · Frankfurter
/// </code>
/// Numbers and dates in <c>culture</c>, words from <see cref="IConversionReceiptTexts"/>: no UI, no resources, shared
/// by the app and the extension. Parts that are unknown (issue time, rate, rates date, source) are left out. Pure.
/// </summary>
public static class ConversionReceiptFormatter
{
    /// <summary>Receipt text of <paramref name="receipt"/>.</summary>
    public static string Format(
        ConversionReceipt receipt,
        IConversionReceiptTexts texts,
        CultureInfo culture,
        ConversionReceiptLayout layout = ConversionReceiptLayout.MultiLine)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(culture);

        var parts = new List<string>(4);
        if (receipt.IssuedAt is { } issued) parts.Add(IssuedLine(issued, culture));
        parts.Add(EquationLine(receipt, culture));
        string rate = RateLine(receipt, texts, culture);
        if (rate.Length > 0) parts.Add(rate);
        string rates = RatesLine(receipt, texts, culture);
        if (rates.Length > 0) parts.Add(rates);

        string separator = layout == ConversionReceiptLayout.SingleLine ? ConversionTexts.Separator : Environment.NewLine;
        return string.Join(separator, parts);
    }

    /// <summary>"December 5, 2026, 2:30 PM" (local date and time of the conversion).</summary>
    internal static string IssuedLine(DateTimeOffset issued, CultureInfo culture)
    {
        string date = ConversionDateFormatter.LongDate(DateOnly.FromDateTime(issued.DateTime), culture);
        string time = issued.ToString(culture.DateTimeFormat.ShortTimePattern, culture);
        return $"{date}, {time}";
    }

    /// <summary>"100.00 USD = 92.41 EUR"; for mixed currencies "100 usd + 50 gbp = 151.20 EUR".</summary>
    internal static string EquationLine(ConversionReceipt receipt, CultureInfo culture)
    {
        string left = receipt.MixedExpression is { } expression
            ? expression.Trim()
            : Money(receipt.Amount, receipt.Source, culture);
        return $"{left} = {Money(receipt.Result, receipt.Target, culture)}";
    }

    /// <summary>"1 USD = 0.9241 EUR · custom rate · incl. 2.5% fee"; empty without anything to say.</summary>
    internal static string RateLine(ConversionReceipt receipt, IConversionReceiptTexts texts, CultureInfo culture)
    {
        var parts = new List<string>(3);
        if (!receipt.IsMixed && receipt.Rate is { } rate && double.IsFinite(rate))
            parts.Add($"1 {receipt.Source} = {AmountFormatter.FormatRate(rate, culture)} {receipt.Target}");
        if (receipt.UsesCustomRate) parts.Add(texts.CustomRate);
        if (receipt.FeePercent is { } fee && fee != 0 && double.IsFinite(fee))
            parts.Add(texts.IncludingFee(PaletteAdjustments.FormatPercent(fee, culture)));
        return string.Join(ConversionTexts.Separator, parts);
    }

    /// <summary>"Rates of December 4, 2026 · Frankfurter"; empty when neither is known.</summary>
    internal static string RatesLine(ConversionReceipt receipt, IConversionReceiptTexts texts, CultureInfo culture)
    {
        var parts = new List<string>(2);
        if (receipt.RatesDate is { } date) parts.Add(texts.RatesOf(ConversionDateFormatter.LongDate(date, culture)));
        if (!string.IsNullOrWhiteSpace(receipt.RatesSource)) parts.Add(receipt.RatesSource.Trim());
        return string.Join(ConversionTexts.Separator, parts);
    }

    private static string Money(double value, string code, CultureInfo culture) =>
        $"{AmountFormatter.Format(value, culture)} {code}";
}
