using System.Globalization;
using xRate.Core.Helpers;

namespace xRate.Core.Tests.Parsing;

public class NumberParserTests
{
    private static bool Parse(string text, string culture, out double value) =>
        NumberParser.Instance.TryParse(text, CultureInfo.GetCultureInfo(culture), out value);

    [Theory]
    // en-US: ',' thousands, '.' decimal.
    [InlineData("en-US", "1234.5", 1234.5)]
    [InlineData("en-US", "1,234.5", 1234.5)]
    [InlineData("en-US", "1,234", 1234)]
    [InlineData("en-US", "1,234,567", 1234567)]
    [InlineData("en-US", "1,5", 1.5)]          // invalid group → decimal (fallback)
    [InlineData("en-US", "1.234", 1.234)]
    [InlineData("en-US", "1 000", 1000)]       // space: always a thousands separator
    [InlineData("en-US", "1.234,56", 1234.56)] // both present: the last one is decimal
    // fr-FR: narrow no-break space (U+202F) or no-break space (U+00A0) as thousands, ',' decimal.
    [InlineData("fr-FR", "1 234,5", 1234.5)]
    [InlineData("fr-FR", "1 234,5", 1234.5)]
    [InlineData("fr-FR", "1 234,5", 1234.5)]
    [InlineData("fr-FR", "1,234", 1.234)]
    [InlineData("fr-FR", "1,5", 1.5)]
    [InlineData("fr-FR", "1.5", 1.5)]          // '.' foreign to the culture, once → decimal
    [InlineData("fr-FR", "1.234.567", 1234567)]
    [InlineData("fr-FR", "1.234,5", 1234.5)]
    // de-DE: '.' thousands, ',' decimal.
    [InlineData("de-DE", "1.234,5", 1234.5)]
    [InlineData("de-DE", "1.234", 1234)]
    [InlineData("de-DE", "1.5", 1.5)]          // invalid group → decimal (fallback)
    [InlineData("de-DE", "1,234", 1.234)]
    [InlineData("de-DE", "1.234.567,89", 1234567.89)]
    // de-CH: apostrophe (’ or ') as thousands, '.' decimal.
    [InlineData("de-CH", "1’234.5", 1234.5)]
    [InlineData("de-CH", "1'234.5", 1234.5)]
    [InlineData("de-CH", "1'234'567", 1234567)]
    [InlineData("de-CH", "1.234", 1.234)]
    [InlineData("de-CH", "1,5", 1.5)]
    // pt-BR: '.' thousands, ',' decimal.
    [InlineData("pt-BR", "1.234,56", 1234.56)]
    [InlineData("pt-BR", "1.234", 1234)]
    [InlineData("pt-BR", "0,99", 0.99)]
    // ja-JP: like en-US, fullwidth digits and punctuation.
    [InlineData("ja-JP", "1,234.5", 1234.5)]
    [InlineData("ja-JP", "１２３４", 1234)]
    [InlineData("ja-JP", "１，２３４．５", 1234.5)]
    // hi-IN: Indian grouping (3 then 2), Devanagari digits.
    [InlineData("hi-IN", "1,00,000", 100000)]
    [InlineData("hi-IN", "12,34,567.5", 1234567.5)]
    [InlineData("hi-IN", "1,234", 1234)]
    [InlineData("hi-IN", "१२३", 123)]
    public void CultureMatrix_ParsesAsExpected(string culture, string text, double expected)
    {
        Assert.True(Parse(text, culture, out double value));
        Assert.Equal(expected, value, precision: 10);
    }

    [Theory]
    [InlineData("١٢٣٫٥", 123.5)]   // Arabic-Indic + Arabic decimal separator
    [InlineData("١٬٢٣٤", 1234)]    // Arabic thousands separator
    [InlineData("۱۲۳", 123)]                 // extended Arabic-Indic (Persian)
    public void ArabicIndicDigits_AreParsed(string text, double expected)
    {
        Assert.True(Parse(text, "en-US", out double value));
        Assert.Equal(expected, value, precision: 10);
    }

    [Theory]
    [InlineData("-12,5", "fr-FR", -12.5)]
    [InlineData("−12.5", "en-US", -12.5)]
    [InlineData("+7", "en-US", 7)]
    [InlineData(".5", "en-US", 0.5)]
    [InlineData("  42  ", "en-US", 42)]
    public void SignsAndEdges_AreParsed(string text, string culture, double expected)
    {
        Assert.True(Parse(text, culture, out double value));
        Assert.Equal(expected, value, precision: 10);
    }

    [Theory]
    [InlineData("", "en-US")]
    [InlineData("   ", "en-US")]
    [InlineData("abc", "en-US")]
    [InlineData("NaN", "en-US")]
    [InlineData("Infinity", "en-US")]
    [InlineData("∞", "en-US")]
    [InlineData("1e5", "en-US")]
    [InlineData("1,2,3", "en-US")]      // invalid groups
    [InlineData("1.234,5.6", "de-DE")]  // repeated decimal
    [InlineData("1,23,456", "en-US")]   // Indian grouping outside an Indian culture
    [InlineData("-", "en-US")]
    [InlineData("12 34", "fr-FR")]
    public void Invalid_IsRejected(string text, string culture)
    {
        Assert.False(Parse(text, culture, out double value));
        Assert.Equal(0, value);
    }

    [Fact]
    public void TooLargeForDouble_IsRejected()
    {
        Assert.False(Parse(new string('9', 400), "en-US", out _));
    }
}
