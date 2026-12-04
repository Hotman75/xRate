using System.Globalization;
using xRate.Core.Parsing;

namespace xRate.Core.Tests.Parsing;

public class QueryParserTests
{
    private static readonly CultureInfo EnUs = CultureInfo.GetCultureInfo("en-US");

    private static ConversionQuery ParseOk(string text, CultureInfo? culture = null)
    {
        QueryParseResult result = QueryParser.Parse(text, culture ?? EnUs);
        Assert.True(result.IsSuccess, $"'{text}' → {result.Status} ({result.Detail})");
        Assert.NotNull(result.Query);
        return result.Query;
    }

    private static void AssertTerm(ConversionTerm term, double amount, string? currency)
    {
        Assert.Equal(amount, term.Amount, precision: 10);
        Assert.Equal(currency, term.Currency?.Value);
    }

    [Fact]
    public void MixedCurrencies_WithTarget_GiveOneTermEach()
    {
        var query = ParseOk("100 usd + 50 eur in gbp");

        Assert.Equal(2, query.Terms.Count);
        AssertTerm(query.Terms[0], 100, "USD");
        AssertTerm(query.Terms[1], 50, "EUR");
        Assert.Equal("GBP", query.Target?.Value);
        Assert.Equal("100 usd + 50 eur in gbp", query.Expression);
    }

    [Fact]
    public void SubtractedTerm_IsNegative()
    {
        var query = ParseOk("100 usd - 50 eur to gbp");

        AssertTerm(query.Terms[0], 100, "USD");
        AssertTerm(query.Terms[1], -50, "EUR");
    }

    [Fact]
    public void SymbolAndFrenchConnectorAndPluralName()
    {
        var query = ParseOk("50 € en yens", CultureInfo.GetCultureInfo("fr-FR"));

        AssertTerm(Assert.Single(query.Terms), 50, "EUR");
        Assert.Equal("JPY", query.Target?.Value);
    }

    [Fact]
    public void SingleCryptoAmount_HasNoTarget()
    {
        var query = ParseOk("1 btc");

        AssertTerm(Assert.Single(query.Terms), 1, "BTC");
        Assert.Null(query.Target);
    }

    [Theory]
    [InlineData("20 usdt eur", 20, "USDT", "EUR")]
    [InlineData("100 usd eur", 100, "USD", "EUR")]
    [InlineData("100 USD EUR", 100, "USD", "EUR")]
    [InlineData("100usdeur", 100, "USD", "EUR")]
    [InlineData("$100 eur", 100, "USD", "EUR")]
    [InlineData("usd eur", 1, "USD", "EUR")]
    public void HistoricalFormat_SecondCurrencyIsTarget(string text, double amount, string from, string to)
    {
        var query = ParseOk(text);

        AssertTerm(Assert.Single(query.Terms), amount, from);
        Assert.Equal(to, query.Target?.Value);
    }

    [Theory]
    [InlineData("$100", 100, "USD")]
    [InlineData("100$", 100, "USD")]
    [InlineData("£20", 20, "GBP")]
    [InlineData("R$50", 50, "BRL")]
    [InlineData("₿2", 2, "BTC")]
    [InlineData("btc", 1, "BTC")]
    public void SymbolsAndBareCurrency(string text, double amount, string currency)
    {
        var query = ParseOk(text);

        AssertTerm(Assert.Single(query.Terms), amount, currency);
        Assert.Null(query.Target);
    }

    [Fact]
    public void PercentExpression_StaysInOneTerm()
    {
        var query = ParseOk("10+5% usd to eur");

        AssertTerm(Assert.Single(query.Terms), 10.5, "USD");
        Assert.Equal("EUR", query.Target?.Value);
    }

    [Fact]
    public void ParenthesizedExpression_StaysInOneTerm()
    {
        var query = ParseOk("2*(3+4) eur");

        AssertTerm(Assert.Single(query.Terms), 14, "EUR");
    }

    [Theory]
    [InlineData("$10 + 5%", 10.5, "USD")]   // "+ 5%" without a currency: attached to the preceding term
    [InlineData("100 usd + 50", 150, "USD")]
    [InlineData("10 usd * 2", 20, "USD")]
    [InlineData("-50 eur", -50, "EUR")]
    public void PieceWithoutCurrency_IsMergedIntoNeighbour(string text, double amount, string currency)
    {
        var query = ParseOk(text);

        AssertTerm(Assert.Single(query.Terms), amount, currency);
    }

    [Fact]
    public void NegativeTermExpression_IsWhollyNegated()
    {
        var query = ParseOk("100 usd - 10+5% eur");

        AssertTerm(query.Terms[0], 100, "USD");
        AssertTerm(query.Terms[1], -10.5, "EUR");
    }

    [Fact]
    public void NegativeTerm_SignAppliesToLeadingOperandOnly()
    {
        var query = ParseOk("100 usd - 10 + 5 eur");

        AssertTerm(query.Terms[0], 100, "USD");
        AssertTerm(query.Terms[1], -5, "EUR");
    }

    [Fact]
    public void NegativeTerm_PercentIncrementThenPlainAddition()
    {
        var query = ParseOk("100 usd - 10+5% + 3 eur");

        AssertTerm(query.Terms[1], -7.5, "EUR");
    }

    [Fact]
    public void LonePercentIncrement_AppliesToPrecedingTerm()
    {
        var query = ParseOk("100 usd + 5% + 20 eur");

        Assert.Equal(2, query.Terms.Count);
        AssertTerm(query.Terms[0], 105, "USD");
        AssertTerm(query.Terms[1], 20, "EUR");
    }

    [Theory]
    [InlineData("100", 100)]
    [InlineData("2*(3+4)", 14)]
    public void AmountOnly_HasNoCurrencyNorTarget(string text, double amount)
    {
        var query = ParseOk(text);

        AssertTerm(Assert.Single(query.Terms), amount, null);
        Assert.Null(query.Target);
    }

    [Fact]
    public void AmountWithTargetOnly_HasNullSource()
    {
        var query = ParseOk("100 to eur");

        AssertTerm(Assert.Single(query.Terms), 100, null);
        Assert.Equal("EUR", query.Target?.Value);
    }

    [Theory]
    [InlineData("100 dollars to euros", "USD", "EUR")]
    [InlineData("100 Dollars → Euros", "USD", "EUR")]
    [InlineData("100 livres sterling en francs suisses", "GBP", "CHF")]
    [InlineData("100 pounds sterling into swiss francs", "GBP", "CHF")]
    [InlineData("100 dollars canadiens en dollars américains", "CAD", "USD")]
    [InlineData("100 dollars de hong kong en euros", "HKD", "EUR")]
    [InlineData("2 onces d'or en euros", "XAU", "EUR")]
    [InlineData("2 once d’argent en euros", "XAG", "EUR")]
    [InlineData("1 bitcoin to ether", "BTC", "ETH")]
    [InlineData("3 gold = silver", "XAU", "XAG")]
    [InlineData("1 or en euros", "XAU", "EUR")]
    [InlineData("10 ÉUROS VERS YÈNS", "EUR", "JPY")]
    public void CurrencyNames_AreResolved(string text, string from, string to)
    {
        var query = ParseOk(text);

        Assert.Equal(from, Assert.Single(query.Terms).Currency?.Value);
        Assert.Equal(to, query.Target?.Value);
    }

    [Theory]
    [InlineData("100 usd to eur")]
    [InlineData("100 usd in eur")]
    [InlineData("100 usd into eur")]
    [InlineData("100 usd en eur")]
    [InlineData("100 usd vers eur")]
    [InlineData("100 usd à eur")]
    [InlineData("100 usd nach eur")]
    [InlineData("100 usd a eur")]
    [InlineData("100 usd para eur")]
    [InlineData("100 usd em eur")]
    [InlineData("100 usd → eur")]
    [InlineData("100 usd -> eur")]
    [InlineData("100 usd => eur")]
    [InlineData("100 usd = eur")]
    [InlineData("100 usd に eur")]
    [InlineData("100usdにeur")]
    [InlineData("100 usd 换成 eur")]
    [InlineData("100 usd 到 eur")]
    [InlineData("100usd换成eur")]
    public void Connectors_InAllLanguages(string text)
    {
        var query = ParseOk(text);

        AssertTerm(Assert.Single(query.Terms), 100, "USD");
        Assert.Equal("EUR", query.Target?.Value);
    }

    [Fact]
    public void ThreeTerms_WithImplicitTarget()
    {
        var query = ParseOk("1 btc + 2 eth - 100 usdt eur");

        Assert.Equal(3, query.Terms.Count);
        AssertTerm(query.Terms[0], 1, "BTC");
        AssertTerm(query.Terms[1], 2, "ETH");
        AssertTerm(query.Terms[2], -100, "USDT");
        Assert.Equal("EUR", query.Target?.Value);
    }

    [Fact]
    public void TryParse_ReturnsQuery()
    {
        Assert.True(QueryParser.TryParse("50 € en yens", EnUs, out var query));
        Assert.Equal("JPY", query.Target?.Value);
    }
}
