namespace xRate.Presentation.Conversions;

/// <summary>Shape of a receipt text (<see cref="ConversionReceiptFormatter"/>).</summary>
public enum ConversionReceiptLayout
{
    /// <summary>One part per line (date, equation, rate and fee, rates date and source).</summary>
    MultiLine,

    /// <summary>The same parts on one line, joined by <see cref="ConversionTexts.Separator"/>.</summary>
    SingleLine,
}
