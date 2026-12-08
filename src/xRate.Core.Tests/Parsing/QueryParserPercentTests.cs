using System.Globalization;
using xRate.Core.Parsing;

namespace xRate.Core.Tests.Parsing;

/// <summary>Percentages in conversion queries: increments (VAT), discounts and "N% of".</summary>
public class QueryParserPercentTests
{
    private static readonly CultureInfo EnUs = CultureInfo.GetCultureInfo("en-US");

    private static ConversionQuery ParseOk(string text, CultureInfo? culture = null)
    {
        QueryParseResult result = QueryParser.Parse(text, culture ?? EnUs);
        Assert.True(result.IsSuccess, $"'{text}' → {result.Status} ({result.Detail})");
        return result.Query!;
    }

    [Theory]
    [InlineData("49.99 usd +20% to eur", 59.988, "USD", "EUR")]
    [InlineData("49.99 usd + 20 % to eur", 59.988, "USD", "EUR")]
    [InlineData("200 eur -15%", 170, "EUR", null)]
    [InlineData("200 eur - 15% in usd", 170, "EUR", "USD")]
    [InlineData("$100 + 8.5%", 108.5, "USD", null)]
    public void IncrementOrDiscount_AppliesToThePrecedingAmount(string text, double amount, string currency, string? target)
    {
        ConversionQuery query = ParseOk(text);

        ConversionTerm term = Assert.Single(query.Terms);
        Assert.Equal(amount, term.Amount, precision: 10);
        Assert.Equal(currency, term.Currency?.Value);
        Assert.Equal(target, query.Target?.Value);
    }

    [Theory]
    [InlineData("15% of 200 eur in usd", 30, "EUR", "USD")]
    [InlineData("15 % of 200 eur in usd", 30, "EUR", "USD")]
    [InlineData("15% of 200 eur", 30, "EUR", null)]
    [InlineData("15% OF €200", 30, "EUR", null)]
    [InlineData("12.5% of 80 usd to eur", 10, "USD", "EUR")]
    [InlineData("15% von 200 eur nach usd", 30, "EUR", "USD")]
    [InlineData("50% of btc", 0.5, "BTC", null)]
    [InlineData("10% of 200 eur + 10%", 22, "EUR", null)]
    [InlineData("15% of 200 eur usd", 30, "EUR", "USD")]   // implicit target
    [InlineData("15%200eur", 30, "EUR", null)]             // without "of" nor spaces
    [InlineData("15% 200 eur", 30, "EUR", null)]
    [InlineData("15 % 200 eur to usd", 30, "EUR", "USD")]
    [InlineData("15%200€$", 30, "EUR", "USD")]
    [InlineData("15% $200", 30, "USD", null)]              // prefix symbol then number
    [InlineData("15% €200", 30, "EUR", null)]
    [InlineData("15% € 200 to usd", 30, "EUR", "USD")]
    [InlineData("15% USD 200", 30, "USD", null)]           // prefix code then number
    [InlineData("15% usd 200 in eur", 30, "USD", "EUR")]
    [InlineData("15% (100+50) eur", 22.5, "EUR", null)]    // opening parenthesis
    [InlineData("10% (50 + 50) usd to eur", 10, "USD", "EUR")]
    public void PercentOf_ScalesTheQuery(string text, double amount, string currency, string? target)
    {
        ConversionQuery query = ParseOk(text);

        ConversionTerm term = Assert.Single(query.Terms);
        Assert.Equal(amount, term.Amount, precision: 10);
        Assert.Equal(currency, term.Currency?.Value);
        Assert.Equal(target, query.Target?.Value);
    }

    [Fact]
    public void PercentOf_InFrenchCulture()
    {
        ConversionQuery query = ParseOk("15,5 % de 200 € en dollars", CultureInfo.GetCultureInfo("fr-FR"));

        ConversionTerm term = Assert.Single(query.Terms);
        Assert.Equal(31, term.Amount, precision: 10);
        Assert.Equal("EUR", term.Currency?.Value);
        Assert.Equal("USD", query.Target?.Value);
    }

    [Fact]
    public void PercentOf_IsDistributedOverTerms()
    {
        ConversionQuery query = ParseOk("10% of 100 usd + 50 eur in gbp");

        Assert.Equal(2, query.Terms.Count);
        Assert.Equal(10, query.Terms[0].Amount, precision: 10);
        Assert.Equal(5, query.Terms[1].Amount, precision: 10);
        Assert.Equal("GBP", query.Target?.Value);
    }

    [Fact]
    public void PercentOf_WithSeveralTargets()
    {
        ConversionQuery query = ParseOk("15% of 200 eur to usd, gbp");

        Assert.Equal(30, Assert.Single(query.Terms).Amount, precision: 10);
        Assert.Equal("USD", query.Target?.Value);
        Assert.Equal("GBP", Assert.Single(query.ExtraTargets).Value);
    }

    [Fact]
    public void PercentOf_WithoutCurrency_IsAmountOnly()
    {
        ConversionQuery query = ParseOk("15% of 200");

        Assert.Equal(30, Assert.Single(query.Terms).Amount, precision: 10);
        Assert.Null(query.Terms[0].Currency);
        Assert.True(query.IsAmountOnly);
    }

    [Theory]
    [InlineData("15% of", QueryParseStatus.SyntaxError)]
    [InlineData("15% of to eur", QueryParseStatus.SyntaxError)]
    [InlineData("200000% of 1000000000 usd", QueryParseStatus.AmountTooLarge)]
    [InlineData("200 eur of 15%", QueryParseStatus.UnknownCurrency)]   // "of" only after a leading percentage
    [InlineData("15% usd", QueryParseStatus.Success)]                  // a currency without a number: not "N% of"
    public void PercentOf_Errors(string text, QueryParseStatus expected)
    {
        Assert.Equal(expected, QueryParser.Parse(text, EnUs).Status);
    }
}
