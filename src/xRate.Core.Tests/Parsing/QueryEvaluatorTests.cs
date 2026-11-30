using System.Globalization;
using xRate.Core.Currencies;
using xRate.Core.Parsing;

namespace xRate.Core.Tests.Parsing;

public class QueryEvaluatorTests
{
    private static readonly CultureInfo EnUs = CultureInfo.GetCultureInfo("en-US");

    /// <summary>Taux fictifs : montant de "to" pour 1 "from".</summary>
    private static readonly Dictionary<(string, string), double> Rates = new()
    {
        { ("USD", "GBP"), 0.8 },
        { ("EUR", "GBP"), 0.85 },
        { ("USD", "EUR"), 0.9 },
        { ("EUR", "JPY"), 160 },
        { ("BTC", "EUR"), 50_000 },
    };

    private static double? Lookup(string from, string to) => Rates.TryGetValue((from, to), out double rate) ? rate : null;

    private static ConversionQuery Parse(string text)
    {
        Assert.True(QueryParser.TryParse(text, EnUs, out var query));
        return query;
    }

    [Theory]
    [InlineData("100 usd + 50 eur in gbp", 122.5, "GBP")]   // 80 + 42.5
    [InlineData("100 usd - 50 eur to gbp", 37.5, "GBP")]
    [InlineData("50 € en yens", 8000, "JPY")]
    [InlineData("10+5% usd to eur", 9.45, "EUR")]
    [InlineData("2*(3+4) eur to gbp", 11.9, "GBP")]
    [InlineData("1 btc eur", 50_000, "EUR")]
    [InlineData("100 usd + 20 gbp in gbp", 100, "GBP")]   // même devise : taux 1, sans appel
    public void Evaluate_ConvertsEachTermThenAdds(string text, double expected, string target)
    {
        QueryEvaluation result = QueryEvaluator.Evaluate(Parse(text), Lookup);

        Assert.Equal(QueryEvaluationStatus.Success, result.Status);
        Assert.Equal(expected, result.Amount, precision: 9);
        Assert.Equal(target, result.Target.Value);
    }

    [Fact]
    public void SameCurrency_DoesNotCallLookup()
    {
        var result = QueryEvaluator.Evaluate(Parse("5 eur to eur"), (_, _) => throw new InvalidOperationException());

        Assert.True(result.IsSuccess);
        Assert.Equal(5, result.Amount);
    }

    [Fact]
    public void Defaults_FillMissingSourceAndTarget()
    {
        var usd = CurrencyCode.Parse("USD");
        var eur = CurrencyCode.Parse("EUR");

        var amountOnly = QueryEvaluator.Evaluate(Parse("100"), Lookup, usd, eur);
        Assert.True(amountOnly.IsSuccess);
        Assert.Equal(90, amountOnly.Amount, precision: 9);

        var noTarget = QueryEvaluator.Evaluate(Parse("1 btc"), Lookup, defaultSource: null, defaultTarget: eur);
        Assert.Equal(50_000, noTarget.Amount, precision: 9);
    }

    [Theory]
    [InlineData("100")]          // ni source ni cible
    [InlineData("100 usd")]      // pas de cible
    [InlineData("100 to eur")]   // pas de source
    public void MissingCurrency_WithoutDefaults(string text)
    {
        Assert.Equal(QueryEvaluationStatus.MissingCurrency, QueryEvaluator.Evaluate(Parse(text), Lookup).Status);
    }

    [Fact]
    public void MissingRate_ReportsPair()
    {
        var result = QueryEvaluator.Evaluate(Parse("100 usd + 50 chf in gbp"), Lookup);

        Assert.Equal(QueryEvaluationStatus.MissingRate, result.Status);
        Assert.Equal("CHF", result.From);
        Assert.Equal("GBP", result.To);
        Assert.Equal(0, result.Amount);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void UnusableRate_IsMissingRate(double rate)
    {
        var result = QueryEvaluator.Evaluate(Parse("100 usd eur"), (_, _) => rate);

        Assert.Equal(QueryEvaluationStatus.MissingRate, result.Status);
    }

    [Fact]
    public void UnknownCurrencyCode_IsReported()
    {
        var query = new ConversionQuery(
            new[] { new ConversionTerm(10, CurrencyCode.Parse("QQQ")) }, CurrencyCode.Parse("EUR"), "10 QQQ");

        var result = QueryEvaluator.Evaluate(query, Lookup);

        Assert.Equal(QueryEvaluationStatus.UnknownCurrency, result.Status);
        Assert.Equal("QQQ", result.From);
    }

    [Fact]
    public void UnknownDefaultTarget_IsReported()
    {
        var result = QueryEvaluator.Evaluate(Parse("10 usd"), Lookup, null, CurrencyCode.Parse("QQQ"));

        Assert.Equal(QueryEvaluationStatus.UnknownCurrency, result.Status);
    }

    [Fact]
    public void NoTerms_IsReported()
    {
        var query = new ConversionQuery(Array.Empty<ConversionTerm>(), CurrencyCode.Parse("EUR"), "");

        Assert.Equal(QueryEvaluationStatus.NoTerms, QueryEvaluator.Evaluate(query, Lookup).Status);
    }

    [Fact]
    public void InfiniteTotal_IsNotFinite()
    {
        var result = QueryEvaluator.Evaluate(Parse("1000000000000 usd eur"), (_, _) => double.MaxValue);

        Assert.Equal(QueryEvaluationStatus.NotFinite, result.Status);
    }
}
