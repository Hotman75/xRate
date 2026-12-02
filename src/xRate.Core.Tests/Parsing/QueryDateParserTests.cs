using System.Globalization;
using xRate.Core.Parsing;

namespace xRate.Core.Tests.Parsing;

/// <summary>Phase 7b, T3 : clause de date finale (« … on 2024-03-01 »), extraction additive.</summary>
public class QueryDateParserTests
{
    private static readonly DateOnly Today = new(2026, 12, 1);
    private static readonly CultureInfo EnUs = CultureInfo.GetCultureInfo("en-US");
    private static readonly CultureInfo FrFr = CultureInfo.GetCultureInfo("fr-FR");
    private static readonly CultureInfo DeDe = CultureInfo.GetCultureInfo("de-DE");
    private static readonly CultureInfo JaJp = CultureInfo.GetCultureInfo("ja-JP");

    private static QueryDateResult Extract(string text, CultureInfo? culture = null) =>
        QueryDateParser.Extract(text, culture ?? EnUs, Today);

    private static void AssertDate(string text, DateOnly expected, string remaining, CultureInfo? culture = null)
    {
        var result = Extract(text, culture);
        Assert.True(result.IsSuccess, $"'{text}' → {result.Status} ({result.Detail})");
        Assert.Equal(expected, result.AsOf);
        Assert.Equal(remaining, result.Text);
    }

    private static void AssertUnchanged(string text, CultureInfo? culture = null)
    {
        var result = Extract(text, culture);
        Assert.Equal(QueryParseStatus.Success, result.Status);
        Assert.Null(result.AsOf);
        Assert.Equal(text, result.Text);
    }

    [Theory]
    [InlineData("100 usd to eur on 2024-03-01")]
    [InlineData("100 usd to eur at 2024-03-01")]
    [InlineData("100 usd to eur as of 2024-03-01")]
    [InlineData("100 usd to eur As Of 2024-03-01")]
    [InlineData("100 usd to eur @ 2024-03-01")]
    [InlineData("100 usd to eur @2024-03-01")]
    [InlineData("100 usd to eur ON 2024-03-01  ")]
    [InlineData("100 usd to eur on 2024/03/01")]
    [InlineData("100 usd to eur on 2024.3.1")]
    public void Iso_WithEveryConnector(string text) =>
        AssertDate(text, new DateOnly(2024, 3, 1), "100 usd to eur");

    [Theory]
    [InlineData("100 usd en eur le 2024-03-01")]
    [InlineData("100 usd en eur au 2024-03-01")]
    [InlineData("100 usd en eur du 2024-03-01")]
    public void Iso_FrenchConnectors(string text) =>
        AssertDate(text, new DateOnly(2024, 3, 1), "100 usd en eur", FrFr);

    [Theory]
    [InlineData("100 usd to eur on March 1, 2024")]
    [InlineData("100 usd to eur on march 1 2024")]
    [InlineData("100 usd to eur on Mar. 1, 2024")]
    [InlineData("100 usd to eur on March 1st, 2024")]
    [InlineData("100 usd to eur on 1 Mar 2024")]
    [InlineData("100 usd to eur on 1st March 2024")]
    public void English_MonthNames(string text) =>
        AssertDate(text, new DateOnly(2024, 3, 1), "100 usd to eur");

    [Theory]
    [InlineData("100 usd en eur le 1er mars 2024")]
    [InlineData("100 usd en eur le 1 mars 2024")]
    [InlineData("100 usd en eur au 1er Mars 2024")]
    public void French_MonthNames(string text) =>
        AssertDate(text, new DateOnly(2024, 3, 1), "100 usd en eur", FrFr);

    [Fact]
    public void French_AccentedAbbreviation()
    {
        AssertDate("100 usd en eur le 29 févr. 2024", new DateOnly(2024, 2, 29), "100 usd en eur", FrFr);
        AssertDate("100 usd en eur le 15 aout 2024", new DateOnly(2024, 8, 15), "100 usd en eur", FrFr);
    }

    [Fact]
    public void CultureMonthNames_AreRecognized() =>
        AssertDate("100 usd nach eur on 1. März 2024", new DateOnly(2024, 3, 1), "100 usd nach eur", DeDe);

    [Fact]
    public void Numeric_FollowsCulture()
    {
        AssertDate("100 usd to eur on 3/1/2024", new DateOnly(2024, 3, 1), "100 usd to eur", EnUs);
        AssertDate("100 usd en eur le 01/03/2024", new DateOnly(2024, 3, 1), "100 usd en eur", FrFr);
        AssertDate("100 usd nach eur on 1.3.2024", new DateOnly(2024, 3, 1), "100 usd nach eur", DeDe);
        AssertDate("100 usd に eur @ 2024/3/1", new DateOnly(2024, 3, 1), "100 usd に eur", JaJp);
    }

    [Fact]
    public void Numeric_TwoDigitYear()
    {
        AssertDate("100 usd en eur le 01/03/24", new DateOnly(2024, 3, 1), "100 usd en eur", FrFr);
    }

    [Fact]
    public void Yesterday_EnglishAndFrench()
    {
        AssertDate("100 usd to eur on yesterday", Today.AddDays(-1), "100 usd to eur");
        AssertDate("100 usd en eur @ hier", Today.AddDays(-1), "100 usd en eur", FrFr);
        AssertDate("100 usd en eur du Hier", Today.AddDays(-1), "100 usd en eur", FrFr);
    }

    [Fact]
    public void Today_GivesNoAsOf_ButRemovesTheClause()
    {
        var result = Extract("100 usd to eur on 2026-12-01");

        Assert.True(result.IsSuccess);
        Assert.Null(result.AsOf);
        Assert.Equal("100 usd to eur", result.Text);
    }

    [Fact]
    public void Future_IsAnError()
    {
        var result = Extract("100 usd to eur on 2026-12-02");

        Assert.Equal(QueryParseStatus.DateInFuture, result.Status);
        Assert.Null(result.AsOf);
        Assert.Equal("2026-12-02", result.Detail);
    }

    [Fact]
    public void TooOld_IsAnError()
    {
        Assert.Equal(QueryParseStatus.DateTooOld, Extract("100 usd to eur on 1999-01-03").Status);
        Assert.Equal(QueryParseStatus.DateTooOld, Extract("100 usd to eur on March 1, 1990").Status);

        var first = Extract("100 usd to eur on 1999-01-04");
        Assert.True(first.IsSuccess);
        Assert.Equal(QueryDateParser.MinDate, first.AsOf);
    }

    [Theory]
    [InlineData("100 usd to eur on 2024-13-45", "2024-13-45")]
    [InlineData("100 usd to eur on 2023-02-29", "2023-02-29")]
    [InlineData("100 usd to eur on Feb 30, 2024", "Feb 30, 2024")]
    [InlineData("100 usd to eur on 31/31/2024", "31/31/2024")]
    public void ImpossibleDate_IsInvalid(string text, string detail)
    {
        var result = Extract(text);

        Assert.Equal(QueryParseStatus.InvalidDate, result.Status);
        Assert.Equal(detail, result.Detail);
    }

    [Theory]
    [InlineData("100 usd to eur")]
    [InlineData("100 usd to eur on")]
    [InlineData("100 usd to eur on monday")]
    [InlineData("100 usd to eur at 1.5")]
    [InlineData("100 usd to eur on 2024")]
    [InlineData("100 usd to eur on March 2024")]
    [InlineData("100 usd to eur on 1 Foo 2024")]
    [InlineData("100 usd to eur on 2024-03-01 please")]
    [InlineData("100 usd on 2024-03-01 to eur")]
    [InlineData("on 2024-03-01")]
    [InlineData("10/3/2024")]
    [InlineData("100 usd 10/3/2024")]
    [InlineData("100 dollars australiens")]
    [InlineData("50 € en yens")]
    public void NonDatedClause_IsLeftUnchanged(string text) => AssertUnchanged(text, FrFr);

    [Fact]
    public void DivisionWithoutConnector_IsNotADate() => AssertUnchanged("10/3/2024", EnUs);
}
