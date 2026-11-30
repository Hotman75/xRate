using System.Globalization;
using xRate.Core.Helpers;
using xRate.Core.Services;

namespace xRate.Core.Tests.Parsing;

public class InputParserCultureTests
{
    private static CultureInfo C(string name) => CultureInfo.GetCultureInfo(name);

    [Theory]
    [InlineData("en-US", "1,234 usd eur", 1234)]
    [InlineData("fr-FR", "1,234 usd eur", 1.234)]
    [InlineData("fr-FR", "1 234,50 € $", 1234.5)]
    [InlineData("de-DE", "1.234 EUR USD", 1234)]
    [InlineData("de-CH", "1'234.5 CHF EUR", 1234.5)]
    [InlineData("pt-BR", "1.234,56 BRL USD", 1234.56)]
    [InlineData("hi-IN", "1,00,000 INR USD", 100000)]
    public void CultureOverload_ReadsAmountInCulture(string culture, string input, double expected)
    {
        var result = InputParser.TryParse(input, C(culture), out double amount, out string from, out string to);

        Assert.Equal(ParseResult.Success, result);
        Assert.Equal(expected, amount, precision: 10);
        Assert.NotEmpty(from);
        Assert.NotEmpty(to);
    }

    [Theory]
    [InlineData("10/0 EUR")]
    [InlineData("2000000000000 EUR")]
    [InlineData("-2000000000000")]
    public void CultureOverload_InvalidOrTooLargeAmount_ReturnsInvalidAmount(string input)
    {
        Assert.Equal(ParseResult.InvalidAmount, InputParser.TryParse(input, C("en-US"), out _, out _, out _));
    }

    [Fact]
    public void CultureOverload_AmountAtLimit_IsAccepted()
    {
        var result = InputParser.TryParse("1 000 000 000 000 EUR", C("fr-FR"), out double amount, out _, out _);

        Assert.Equal(ParseResult.AmountOnly, result);
        Assert.Equal(1_000_000_000_000, amount);
    }

    [Fact]
    public void TryExtractAmount_CultureOverload_EvaluatesExpression()
    {
        Assert.True(InputParser.TryExtractAmount("2,5 * 2", C("fr-FR"), out double amount));
        Assert.Equal(5, amount);
    }

    [Fact]
    public void GluedThreeLetterCodes_KeepHistoricalReading()
    {
        var result = InputParser.TryParse("100 eurusd", out double amount, out string from, out string to);

        Assert.Equal(ParseResult.Success, result);
        Assert.Equal(100, amount);
        Assert.Equal("EUR", from);
        Assert.Equal("USD", to);
    }

    /// <summary>
    /// Dépend de l'extension de <see cref="CurrencyService.IsValidCurrencyCode"/> aux codes de 4–5 lettres
    /// (travail du module Devises, en parallèle) : ignoré tant que USDT n'est pas reconnu.
    /// </summary>
    [Fact]
    public void FourLetterCode_Usdt_IsRecognised()
    {
        Assert.SkipUnless(CurrencyService.IsValidCurrencyCode("USDT"),
            "En attente : CurrencyService.IsValidCurrencyCode ne reconnaît pas encore les codes de 4 lettres (USDT).");

        var result = InputParser.TryParse("20 usdt", out double amount, out string from, out string to);
        Assert.Equal(ParseResult.AmountOnly, result);
        Assert.Equal(20, amount);
        Assert.Equal("USDT", from);
        Assert.Empty(to);

        result = InputParser.TryParse("20 usdt eur", C("fr-FR"), out amount, out from, out to);
        Assert.Equal(ParseResult.Success, result);
        Assert.Equal("USDT", from);
        Assert.Equal("EUR", to);
    }
}
