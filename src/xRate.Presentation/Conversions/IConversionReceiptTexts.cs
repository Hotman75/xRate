namespace xRate.Presentation.Conversions;

/// <summary>
/// Localized words of a receipt (<see cref="ConversionReceiptFormatter"/>), so the formatter stays free of resources:
/// the app adapts its texts (<see cref="AppConversionReceiptTexts"/>), the extension its own. Dates and percents are
/// already formatted by the caller.
/// </summary>
public interface IConversionReceiptTexts
{
    /// <summary>"Rates of {0}" (date of the rates used).</summary>
    string RatesOf(string date);

    /// <summary>"incl. {0}% fee".</summary>
    string IncludingFee(string percent);

    /// <summary>"custom rate".</summary>
    string CustomRate { get; }
}
