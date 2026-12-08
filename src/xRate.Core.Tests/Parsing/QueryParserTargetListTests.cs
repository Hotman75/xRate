using System.Globalization;
using xRate.Core.Parsing;

namespace xRate.Core.Tests.Parsing;

/// <summary>Several targets after the connector: "100 usd to eur, gbp, jpy" (ConversionQuery.ExtraTargets).</summary>
public class QueryParserTargetListTests
{
    private static readonly CultureInfo EnUs = CultureInfo.GetCultureInfo("en-US");
    private static readonly CultureInfo FrFr = CultureInfo.GetCultureInfo("fr-FR");

    private static ConversionQuery ParseOk(string text, CultureInfo? culture = null)
    {
        QueryParseResult result = QueryParser.Parse(text, culture ?? EnUs);
        Assert.True(result.IsSuccess, $"'{text}' → {result.Status} ({result.Detail})");
        return result.Query!;
    }

    private static string[] Codes(IEnumerable<xRate.Core.Currencies.CurrencyCode> codes) => codes.Select(c => c.Value).ToArray();

    [Theory]
    [InlineData("100 usd to eur, gbp, jpy")]
    [InlineData("100 usd to eur,gbp,jpy")]
    [InlineData("100 usd in eur gbp jpy")]
    [InlineData("100 usd → eur/gbp/jpy")]
    [InlineData("100 usd -> eur / gbp / jpy")]
    [InlineData("100 usd to eur; gbp; jpy")]
    [InlineData("100 usd to eur, gbp jpy")]
    [InlineData("100 usd to euros, livres sterling, yens")]
    [InlineData("100 usd to eur, gbp, jpy,")]    // trailing separator while typing
    [InlineData("100 usd to eur, gbp, eur, jpy")] // duplicates dropped
    public void SeveralTargets_FirstIsTarget_OthersAreExtra(string text)
    {
        ConversionQuery query = ParseOk(text);

        ConversionTerm term = Assert.Single(query.Terms);
        Assert.Equal(100, term.Amount, precision: 10);
        Assert.Equal("USD", term.Currency?.Value);
        Assert.Equal("EUR", query.Target?.Value);
        Assert.Equal(["GBP", "JPY"], Codes(query.ExtraTargets));
        Assert.Equal(["EUR", "GBP", "JPY"], Codes(query.Targets));
    }

    [Fact]
    public void SingleTarget_HasNoExtraTargets()
    {
        ConversionQuery query = ParseOk("100 usd to eur");

        Assert.Empty(query.ExtraTargets);
        Assert.Equal(["EUR"], Codes(query.Targets));
    }

    [Fact]
    public void NoTarget_HasNoTargets()
    {
        ConversionQuery query = ParseOk("100 usd");

        Assert.Empty(query.ExtraTargets);
        Assert.Empty(query.Targets);
    }

    [Theory]
    [InlineData("1,5 usd en eur, gbp", 1.5)]
    [InlineData("1,5 usd en eur,gbp", 1.5)]
    [InlineData("1 234,5 usd en eur, gbp", 1234.5)]
    public void CommaDecimalCulture_DecimalCommaIsNotASeparator(string text, double amount)
    {
        ConversionQuery query = ParseOk(text, FrFr);

        Assert.Equal(amount, Assert.Single(query.Terms).Amount, precision: 10);
        Assert.Equal("EUR", query.Target?.Value);
        Assert.Equal(["GBP"], Codes(query.ExtraTargets));
    }

    [Fact]
    public void MultipleTerms_WithSeveralTargets()
    {
        ConversionQuery query = ParseOk("100 usd + 50 eur in gbp, jpy");

        Assert.Equal(2, query.Terms.Count);
        Assert.Equal("GBP", query.Target?.Value);
        Assert.Equal(["JPY"], Codes(query.ExtraTargets));
    }

    [Fact]
    public void DateClause_WithSeveralTargets()
    {
        QueryParseResult result = QueryParser.Parse("100 usd to eur, gbp on 2024-03-01", EnUs, new DateOnly(2026, 12, 5));

        Assert.True(result.IsSuccess, $"{result.Status} ({result.Detail})");
        Assert.Equal(new DateOnly(2024, 3, 1), result.Query!.AsOf);
        Assert.Equal(["GBP"], Codes(result.Query.ExtraTargets));
    }

    [Fact]
    public void UpToMaxTargets_AreAccepted()
    {
        ConversionQuery query = ParseOk("1 usd to eur, gbp, jpy, chf, cad");

        Assert.Equal(ConversionQuery.MaxTargets, query.Targets.Count);
    }

    [Theory]
    [InlineData("1 usd to eur, gbp, jpy, chf, cad, aud", "aud")] // more than MaxTargets
    [InlineData("100 usd to eur,, gbp", ",")]
    [InlineData("100 usd to , eur", ",")]
    [InlineData("100 usd to eur / / gbp", "/")]
    [InlineData("100 usd to eur, 5", "5")]
    [InlineData("100 usd, eur to gbp", ",")]                    // list only after the connector
    [InlineData("100 usd eur, gbp", ",")]                       // no connector: no list
    [InlineData("100, usd", ",")]
    public void MalformedList_IsSyntaxError(string text, string detail)
    {
        QueryParseResult result = QueryParser.Parse(text, EnUs);

        Assert.Equal(QueryParseStatus.SyntaxError, result.Status);
        Assert.Equal(detail, result.Detail);
    }

    [Fact]
    public void ImplicitTarget_Single()
    {
        ConversionQuery query = ParseOk("100 usd eur");
        Assert.Equal("EUR", query.Target?.Value);
        Assert.Empty(query.ExtraTargets);
    }

    [Theory]
    [InlineData("15€$¥£", 15, "EUR")]
    [InlineData("15 € $ ¥ £", 15, "EUR")]
    [InlineData("€15 $¥£", 15, "EUR")]
    [InlineData("15eur usd jpy gbp", 15, "EUR")]
    [InlineData("15 euros dollars yens livres", 15, "EUR")]
    [InlineData("eur 15 usd jpy gbp", 15, "EUR")]
    public void ImplicitTargets_WithoutConnectorNorSeparator(string text, double amount, string source)
    {
        ConversionQuery query = ParseOk(text);

        ConversionTerm term = Assert.Single(query.Terms);
        Assert.Equal(amount, term.Amount, precision: 10);
        Assert.Equal(source, term.Currency?.Value);
        Assert.Equal(["USD", "JPY", "GBP"], Codes(query.Targets));
    }

    [Fact]
    public void ImplicitTargets_WithoutAmount_MeanOne()
    {
        ConversionQuery query = ParseOk("btc usd eur");

        Assert.Equal(1, Assert.Single(query.Terms).Amount, precision: 10);
        Assert.Equal("BTC", query.Terms[0].Currency?.Value);
        Assert.Equal(["USD", "EUR"], Codes(query.Targets));
    }

    [Fact]
    public void ImplicitTargets_AfterSeveralTerms()
    {
        ConversionQuery query = ParseOk("100 usd + 50 eur gbp jpy");

        Assert.Equal(2, query.Terms.Count);
        Assert.Equal("EUR", query.Terms[1].Currency?.Value);
        Assert.Equal(["GBP", "JPY"], Codes(query.Targets));
    }

    [Fact]
    public void ImplicitTargets_MoreThanMax_IsSyntaxError()
    {
        QueryParseResult result = QueryParser.Parse("1 usd eur gbp jpy chf cad aud", EnUs);

        Assert.Equal(QueryParseStatus.SyntaxError, result.Status);
        Assert.Equal("aud", result.Detail);
    }
}
