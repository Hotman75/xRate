namespace xRate.Core.Settings;

/// <summary>Decimal separator of the formatted copies (copy result, copy rate); the display is unchanged.</summary>
public enum CopyDecimalSeparator
{
    /// <summary>The separator of the interface language (default).</summary>
    Automatic,

    /// <summary>Always a period: 1234.56.</summary>
    Period,

    /// <summary>Always a comma: 1234,56.</summary>
    Comma
}
