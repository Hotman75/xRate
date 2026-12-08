using System.Globalization;
using xRate.Core.Settings;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.Tests.Formatting;

/// <summary>Decimal separator of the formatted copies: Automatic keeps the culture, Period / Comma force it.</summary>
public class CopyCultureTests
{
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");
    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

    [Theory]
    [InlineData("en-US")]
    [InlineData("fr-FR")]
    [InlineData("de-DE")]
    [InlineData("ja-JP")]
    public void Automatic_ReturnsTheSameCulture(string name)
    {
        CultureInfo culture = CultureInfo.GetCultureInfo(name);

        Assert.Same(culture, CopyCulture.Resolve(culture, CopyDecimalSeparator.Automatic));
    }

    [Fact]
    public void UnknownValue_ReturnsTheSameCulture()
    {
        Assert.Same(Fr, CopyCulture.Resolve(Fr, (CopyDecimalSeparator)42));
    }

    [Fact]
    public void SameSeparatorAsTheCulture_ReturnsTheSameCulture()
    {
        Assert.Same(En, CopyCulture.Resolve(En, CopyDecimalSeparator.Period));
        Assert.Same(Fr, CopyCulture.Resolve(Fr, CopyDecimalSeparator.Comma));
    }

    [Theory]
    [InlineData("en-US", CopyDecimalSeparator.Comma, "1234,56", "1,0834")]
    [InlineData("ja-JP", CopyDecimalSeparator.Comma, "1234,56", "1,0834")]
    [InlineData("fr-FR", CopyDecimalSeparator.Period, "1234.56", "1.0834")]
    [InlineData("de-DE", CopyDecimalSeparator.Period, "1234.56", "1.0834")]
    [InlineData("pt-BR", CopyDecimalSeparator.Period, "1234.56", "1.0834")]
    public void Forced_PlainFormatsUseTheChosenSeparator(string name, CopyDecimalSeparator separator, string amount, string rate)
    {
        CultureInfo copy = CopyCulture.Resolve(CultureInfo.GetCultureInfo(name), separator);

        Assert.Equal(amount, AmountFormatter.FormatPlain(1234.56, copy));
        Assert.Equal(rate, AmountFormatter.FormatRatePlain(1.0834, copy));
        Assert.True(copy.IsReadOnly);
    }

    [Theory]
    [InlineData("en-US", CopyDecimalSeparator.Comma)]
    [InlineData("fr-FR", CopyDecimalSeparator.Period)]
    [InlineData("de-DE", CopyDecimalSeparator.Period)]
    public void Forced_LargeSmallAndNegativeValues_AtMostOneSeparatorAndNoGrouping(string name, CopyDecimalSeparator separator)
    {
        CultureInfo copy = CopyCulture.Resolve(CultureInfo.GetCultureInfo(name), separator);
        char expected = separator == CopyDecimalSeparator.Comma ? ',' : '.';
        char other = expected == ',' ? '.' : ',';

        foreach (string? text in new[]
        {
            AmountFormatter.FormatPlain(1234567890123.45, copy),
            AmountFormatter.FormatPlain(-98765.4321, copy),
            AmountFormatter.FormatPlain(0.000012345, copy),
            AmountFormatter.FormatRatePlain(42851.0274, copy),
            AmountFormatter.FormatRatePlain(0.0000166, copy),
            AmountFormatter.FormatRatePlain(-1.5, copy),
        })
        {
            Assert.NotNull(text);
            Assert.True(text.Count(c => c == expected) <= 1, text);
            Assert.DoesNotContain(other, text);
            Assert.DoesNotContain(' ', text);
            Assert.DoesNotContain(' ', text);
            Assert.DoesNotContain(' ', text);
        }
        Assert.Equal($"-98765{expected}43", AmountFormatter.FormatPlain(-98765.4321, copy)!.Replace('−', '-'));
    }

    [Fact]
    public void Forced_DoesNotChangeTheSourceCulture()
    {
        CultureInfo en = new("en-US");

        _ = CopyCulture.Resolve(en, CopyDecimalSeparator.Comma);

        Assert.Equal(".", en.NumberFormat.NumberDecimalSeparator);
    }

    [Fact]
    public void Forced_GroupSeparatorEqualToTheDecimalOne_IsReplaced()
    {
        var culture = new CultureInfo("en-US");
        culture.NumberFormat.NumberGroupSeparator = ",";
        culture.NumberFormat.NumberDecimalSeparator = ",";

        CultureInfo copy = CopyCulture.Resolve(culture, CopyDecimalSeparator.Comma);

        Assert.NotSame(culture, copy);
        Assert.Equal(",", copy.NumberFormat.NumberDecimalSeparator);
        Assert.NotEqual(",", copy.NumberFormat.NumberGroupSeparator);
    }

    [Fact]
    public void CopyTextBuilder_FollowsTheResolvedCulture()
    {
        CultureInfo copy = CopyCulture.Resolve(En, CopyDecimalSeparator.Comma);

        Assert.Equal("1371,13", CopyTextBuilder.Amount(1371.13, copy));
    }
}
