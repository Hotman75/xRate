using System.Globalization;
using xRate.Core.Helpers;

namespace xRate.Core.Tests.Parsing;

public class NumberParserTests
{
    private static bool Parse(string text, string culture, out double value) =>
        NumberParser.Instance.TryParse(text, CultureInfo.GetCultureInfo(culture), out value);

    [Theory]
    // en-US : ',' milliers, '.' décimal.
    [InlineData("en-US", "1234.5", 1234.5)]
    [InlineData("en-US", "1,234.5", 1234.5)]
    [InlineData("en-US", "1,234", 1234)]
    [InlineData("en-US", "1,234,567", 1234567)]
    [InlineData("en-US", "1,5", 1.5)]          // groupe invalide → décimal (repli)
    [InlineData("en-US", "1.234", 1.234)]
    [InlineData("en-US", "1 000", 1000)]       // espace : toujours un séparateur de milliers
    [InlineData("en-US", "1.234,56", 1234.56)] // les deux présents : le dernier est décimal
    // fr-FR : espace fine insécable (U+202F) ou insécable (U+00A0) en milliers, ',' décimal.
    [InlineData("fr-FR", "1 234,5", 1234.5)]
    [InlineData("fr-FR", "1 234,5", 1234.5)]
    [InlineData("fr-FR", "1 234,5", 1234.5)]
    [InlineData("fr-FR", "1,234", 1.234)]
    [InlineData("fr-FR", "1,5", 1.5)]
    [InlineData("fr-FR", "1.5", 1.5)]          // '.' étranger à la culture, une fois → décimal
    [InlineData("fr-FR", "1.234.567", 1234567)]
    [InlineData("fr-FR", "1.234,5", 1234.5)]
    // de-DE : '.' milliers, ',' décimal.
    [InlineData("de-DE", "1.234,5", 1234.5)]
    [InlineData("de-DE", "1.234", 1234)]
    [InlineData("de-DE", "1.5", 1.5)]          // groupe invalide → décimal (repli)
    [InlineData("de-DE", "1,234", 1.234)]
    [InlineData("de-DE", "1.234.567,89", 1234567.89)]
    // de-CH : apostrophe (’ ou ') en milliers, '.' décimal.
    [InlineData("de-CH", "1’234.5", 1234.5)]
    [InlineData("de-CH", "1'234.5", 1234.5)]
    [InlineData("de-CH", "1'234'567", 1234567)]
    [InlineData("de-CH", "1.234", 1.234)]
    [InlineData("de-CH", "1,5", 1.5)]
    // pt-BR : '.' milliers, ',' décimal.
    [InlineData("pt-BR", "1.234,56", 1234.56)]
    [InlineData("pt-BR", "1.234", 1234)]
    [InlineData("pt-BR", "0,99", 0.99)]
    // ja-JP : comme en-US, chiffres et ponctuation pleine chasse.
    [InlineData("ja-JP", "1,234.5", 1234.5)]
    [InlineData("ja-JP", "１２３４", 1234)]
    [InlineData("ja-JP", "１，２３４．５", 1234.5)]
    // hi-IN : groupement indien (3 puis 2), chiffres devanagari.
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
    [InlineData("١٢٣٫٥", 123.5)]   // arabe-indien + séparateur décimal arabe
    [InlineData("١٬٢٣٤", 1234)]    // séparateur de milliers arabe
    [InlineData("۱۲۳", 123)]                 // arabe-indien étendu (persan)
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
    [InlineData("1,2,3", "en-US")]      // groupes invalides
    [InlineData("1.234,5.6", "de-DE")]  // décimal répété
    [InlineData("1,23,456", "en-US")]   // groupement indien hors culture indienne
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
