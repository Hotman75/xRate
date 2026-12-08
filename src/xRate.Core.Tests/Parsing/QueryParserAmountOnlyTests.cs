using System.Globalization;
using xRate.Core.Parsing;

namespace xRate.Core.Tests.Parsing;

/// <summary>An amount without any currency ("100"): ConversionQuery.IsAmountOnly, parse unchanged.</summary>
public class QueryParserAmountOnlyTests
{
    private static readonly CultureInfo EnUs = CultureInfo.GetCultureInfo("en-US");

    [Theory]
    [InlineData("100", 100)]
    [InlineData("10+5", 15)]
    [InlineData("2*(3+4)", 14)]
    [InlineData("100 + 10%", 110)]
    public void NumberAlone_IsAmountOnly_WithTheSameShapeAsBefore(string text, double amount)
    {
        QueryParseResult result = QueryParser.Parse(text, EnUs);

        Assert.True(result.IsSuccess);
        ConversionQuery query = result.Query!;
        ConversionTerm term = Assert.Single(query.Terms);
        Assert.Equal(amount, term.Amount, precision: 10);
        Assert.Null(term.Currency);
        Assert.Null(query.Target);
        Assert.Empty(query.ExtraTargets);
        Assert.True(query.IsAmountOnly);
    }

    [Theory]
    [InlineData("100 usd")]
    [InlineData("100 to eur")]
    [InlineData("btc")]
    [InlineData("100 usd eur")]
    [InlineData("100 + 50 eur")]
    public void AnyCurrency_IsNotAmountOnly(string text)
    {
        Assert.False(QueryParser.Parse(text, EnUs).Query!.IsAmountOnly);
    }
}
