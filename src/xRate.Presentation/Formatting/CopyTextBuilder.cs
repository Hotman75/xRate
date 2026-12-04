using System.Globalization;
using xRate.Core.Currencies;

namespace xRate.Presentation.Formatting;

/// <summary>
/// Clipboard texts in the culture's format (decimal separator of the language, no digit grouping
/// so the value can be pasted into a spreadsheet or a calculator). Null when the value is unknown.
/// </summary>
public static class CopyTextBuilder
{
    /// <summary>Amount only ("1371,13").</summary>
    public static string? Amount(double? amount, CultureInfo culture) =>
        AmountFormatter.FormatPlain(amount, culture);

    /// <summary>Amount and code ("1371,13 USD").</summary>
    public static string? AmountWithCode(double? amount, CurrencyCode code, CultureInfo culture) =>
        AmountFormatter.FormatPlain(amount, culture) is { } text ? $"{text} {code.Value}" : null;

    /// <summary>Rate only ("1,0969").</summary>
    public static string? Rate(double? rate, CultureInfo culture) =>
        AmountFormatter.FormatRatePlain(rate, culture);

    /// <summary>Text for <paramref name="kind"/>.</summary>
    public static string? Build(CopyKind kind, double? amount, double? rate, CurrencyCode code, CultureInfo culture) => kind switch
    {
        CopyKind.Amount => Amount(amount, culture),
        CopyKind.AmountWithCode => AmountWithCode(amount, code, culture),
        CopyKind.Rate => Rate(rate, culture),
        _ => null
    };
}
