using xRate.Core.Helpers;

namespace xRate.Core.Tests.Helpers;

public class InputParserTests
{
    [Theory]
    [InlineData("100 EUR to USD", 100, "EUR", "USD")]
    [InlineData("100 eur usd", 100, "EUR", "USD")]
    [InlineData("50usd eur", 50, "USD", "EUR")]
    [InlineData("€20 $", 20, "EUR", "USD")]
    [InlineData("100 C$ USD", 100, "CAD", "USD")]
    [InlineData("10 + 5 GBP in JPY", 15, "GBP", "JPY")]
    [InlineData("1,5 EUR USD", 1.5, "EUR", "USD")]
    [InlineData("1.234,56 EUR USD", 1234.56, "EUR", "USD")]
    [InlineData("1,234.56 EUR USD", 1234.56, "EUR", "USD")]
    public void AmountAndTwoCurrencies_ReturnsSuccess(string input, double expectedAmount, string expectedFrom, string expectedTo)
    {
        var result = InputParser.TryParse(input, out double amount, out string from, out string to);

        Assert.Equal(ParseResult.Success, result);
        Assert.Equal(expectedAmount, amount, precision: 10);
        Assert.Equal(expectedFrom, from);
        Assert.Equal(expectedTo, to);
    }

    [Fact]
    public void AmountOnly_ReturnsAmountOnlyWithoutCurrency()
    {
        var result = InputParser.TryParse("100", out double amount, out string from, out string to);

        Assert.Equal(ParseResult.AmountOnly, result);
        Assert.Equal(100, amount);
        Assert.Empty(from);
        Assert.Empty(to);
    }

    [Fact]
    public void AmountWithSingleCurrency_ReturnsAmountOnlyWithFrom()
    {
        var result = InputParser.TryParse("42 GBP", out double amount, out string from, out string to);

        Assert.Equal(ParseResult.AmountOnly, result);
        Assert.Equal(42, amount);
        Assert.Equal("GBP", from);
        Assert.Empty(to);
    }

    [Fact]
    public void SameCurrencyTwice_IsNotUsedAsTarget()
    {
        var result = InputParser.TryParse("100 EUR EUR", out _, out string from, out string to);

        Assert.Equal(ParseResult.AmountOnly, result);
        Assert.Equal("EUR", from);
        Assert.Empty(to);
    }

    [Fact]
    public void CurrencyOnly_DefaultsAmountToOne()
    {
        var result = InputParser.TryParse("EUR", out double amount, out string from, out string to);

        Assert.Equal(ParseResult.CurrencyOnly, result);
        Assert.Equal(1, amount);
        Assert.Equal("EUR", from);
        Assert.Empty(to);
    }

    [Fact]
    public void TwoCurrenciesWithoutAmount_ReturnsSuccessWithAmountOne()
    {
        var result = InputParser.TryParse("eur usd", out double amount, out string from, out string to);

        Assert.Equal(ParseResult.Success, result);
        Assert.Equal(1, amount);
        Assert.Equal("EUR", from);
        Assert.Equal("USD", to);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("xyz")]
    public void EmptyOrUnknownText_ReturnsIncomplete(string input)
    {
        Assert.Equal(ParseResult.Incomplete, InputParser.TryParse(input, out _, out _, out _));
    }

    [Theory]
    [InlineData("10/0 EUR")]
    [InlineData("0/0 EUR")]
    [InlineData("2000000000000 EUR")]
    [InlineData("-2000000000000")]
    public void InvalidOrTooLargeAmount_ReturnsInvalidAmount(string input)
    {
        Assert.Equal(ParseResult.InvalidAmount, InputParser.TryParse(input, out _, out _, out _));
    }

    [Fact]
    public void AmountAtLimit_IsAccepted()
    {
        var result = InputParser.TryParse("1000000000000 EUR", out double amount, out _, out _);

        Assert.Equal(ParseResult.AmountOnly, result);
        Assert.Equal(1_000_000_000_000, amount);
    }

    [Fact]
    public void TryExtractAmount_EvaluatesExpression()
    {
        Assert.True(InputParser.TryExtractAmount("2 * 21", out double amount));
        Assert.Equal(42, amount);
    }
}
