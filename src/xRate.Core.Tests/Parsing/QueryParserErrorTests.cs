using System.Globalization;
using xRate.Core.Parsing;

namespace xRate.Core.Tests.Parsing;

public class QueryParserErrorTests
{
    private static readonly CultureInfo EnUs = CultureInfo.GetCultureInfo("en-US");

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Blank_IsEmpty(string? text)
    {
        Assert.Equal(QueryParseStatus.Empty, QueryParser.Parse(text, EnUs).Status);
        Assert.False(QueryParser.TryParse(text, EnUs, out var query));
        Assert.Null(query);
    }

    [Theory]
    [InlineData("10/0 eur", QueryParseStatus.DivisionByZero)]
    [InlineData("100 usd + 5/0 eur in gbp", QueryParseStatus.DivisionByZero)]
    [InlineData("100 usd to", QueryParseStatus.MissingTarget)]
    [InlineData("100 usd eur gbp", QueryParseStatus.SyntaxError)]
    [InlineData("100 usd to eur 5", QueryParseStatus.SyntaxError)]   // several targets are allowed ("to eur gbp"), not a number
    [InlineData("100 usd to eur to gbp", QueryParseStatus.SyntaxError)]
    [InlineData("100 usd to 5", QueryParseStatus.SyntaxError)]
    [InlineData("to eur", QueryParseStatus.SyntaxError)]
    [InlineData("10 + usd", QueryParseStatus.SyntaxError)]
    [InlineData("100 usd 50", QueryParseStatus.SyntaxError)]
    [InlineData("100 usd + eur", QueryParseStatus.SyntaxError)]
    [InlineData("100 usd !", QueryParseStatus.SyntaxError)]
    [InlineData("2000000000000 usd", QueryParseStatus.AmountTooLarge)]
    [InlineData("100 usd please", QueryParseStatus.UnknownCurrency)]
    [InlineData("100 xyz", QueryParseStatus.UnknownCurrency)]
    [InlineData("100 ₳", QueryParseStatus.UnknownCurrency)]
    [InlineData("100 argent en euros", QueryParseStatus.AmbiguousCurrency)]
    [InlineData("100 francs en euros", QueryParseStatus.AmbiguousCurrency)]
    [InlineData("100 pesos to usd", QueryParseStatus.AmbiguousCurrency)]
    public void InvalidQuery_ReportsReason(string text, QueryParseStatus expected)
    {
        QueryParseResult result = QueryParser.Parse(text, EnUs);

        Assert.Equal(expected, result.Status);
        Assert.Null(result.Query);
        Assert.False(QueryParser.TryParse(text, EnUs, out _));
    }

    [Fact]
    public void InvalidNumber_InCulture()
    {
        Assert.Equal(QueryParseStatus.InvalidNumber, QueryParser.Parse("1,2,3 eur", CultureInfo.GetCultureInfo("fr-FR")).Status);
    }

    [Fact]
    public void UnknownWord_IsReportedInDetail()
    {
        QueryParseResult result = QueryParser.Parse("100 usd please", EnUs);

        Assert.Equal("please", result.Detail);
    }
}
