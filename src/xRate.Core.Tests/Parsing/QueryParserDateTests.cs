using System.Globalization;
using xRate.Core.Parsing;

namespace xRate.Core.Tests.Parsing;

/// <summary>Phase 7b, T3 : branchement de la clause de date dans <see cref="QueryParser"/>.</summary>
public class QueryParserDateTests
{
    private static readonly DateOnly Today = new(2026, 12, 1);
    private static readonly CultureInfo EnUs = CultureInfo.GetCultureInfo("en-US");
    private static readonly CultureInfo FrFr = CultureInfo.GetCultureInfo("fr-FR");

    private static ConversionQuery ParseOk(string text, CultureInfo? culture = null)
    {
        var result = QueryParser.Parse(text, culture ?? EnUs, Today);
        Assert.True(result.IsSuccess, $"'{text}' → {result.Status} ({result.Detail})");
        Assert.NotNull(result.Query);
        return result.Query;
    }

    [Fact]
    public void DatedQuery_SetsAsOf_AndKeepsTheFullExpression()
    {
        var query = ParseOk("100 usd to eur on 2024-03-01");

        Assert.Equal(new DateOnly(2024, 3, 1), query.AsOf);
        Assert.Single(query.Terms);
        Assert.Equal(100, query.Terms[0].Amount, precision: 10);
        Assert.Equal("USD", query.Terms[0].Currency?.Value);
        Assert.Equal("EUR", query.Target?.Value);
        Assert.Equal("100 usd to eur on 2024-03-01", query.Expression);
    }

    [Fact]
    public void DatedQuery_French()
    {
        var query = ParseOk("100 dollars en euros le 1er mars 2024", FrFr);

        Assert.Equal(new DateOnly(2024, 3, 1), query.AsOf);
        Assert.Equal("USD", query.Terms[0].Currency?.Value);
        Assert.Equal("EUR", query.Target?.Value);
    }

    [Fact]
    public void DatedQuery_WithoutTarget()
    {
        var query = ParseOk("100 usd @ yesterday");

        Assert.Equal(Today.AddDays(-1), query.AsOf);
        Assert.Null(query.Target);
    }

    [Fact]
    public void UndatedQuery_HasNoAsOf()
    {
        var query = ParseOk("100 usd to eur");
        Assert.Null(query.AsOf);
    }

    [Fact]
    public void TodayClause_GivesCurrentRates()
    {
        var query = ParseOk("100 usd to eur on 2026-12-01");
        Assert.Null(query.AsOf);
        Assert.Equal("EUR", query.Target?.Value);
    }

    [Fact]
    public void DivisionWithoutConnector_StaysADivision()
    {
        var query = ParseOk("10/3/2024");

        Assert.Null(query.AsOf);
        Assert.Single(query.Terms);
        Assert.Equal(10.0 / 3 / 2024, query.Terms[0].Amount, precision: 10);
    }

    [Theory]
    [InlineData("100 usd to eur on 2026-12-02", QueryParseStatus.DateInFuture, "2026-12-02")]
    [InlineData("100 usd to eur on 1998-12-31", QueryParseStatus.DateTooOld, "1998-12-31")]
    [InlineData("100 usd to eur on 2024-02-30", QueryParseStatus.InvalidDate, "2024-02-30")]
    public void DateErrors_AreReported(string text, QueryParseStatus status, string detail)
    {
        var result = QueryParser.Parse(text, EnUs, Today);

        Assert.Equal(status, result.Status);
        Assert.Null(result.Query);
        Assert.Equal(detail, result.Detail);
        Assert.False(QueryParser.TryParse(text, EnUs, Today, out _));
    }

    [Fact]
    public void TryParse_WithToday_ReturnsTheDatedQuery()
    {
        Assert.True(QueryParser.TryParse("50 gbp in usd as of March 1, 2024", EnUs, Today, out var query));
        Assert.Equal(new DateOnly(2024, 3, 1), query.AsOf);
    }

    [Fact]
    public void OverloadWithoutToday_UsesTheLocalDate()
    {
        var result = QueryParser.Parse("100 usd to eur on 2024-03-01", EnUs);
        Assert.Equal(new DateOnly(2024, 3, 1), result.Query?.AsOf);
    }
}
