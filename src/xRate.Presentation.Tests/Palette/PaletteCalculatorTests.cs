using xRate.Core.Parsing;
using xRate.Presentation.Palette;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette;

public class PaletteCalculatorTests
{
    private static PaletteComputation Compute(string query, PaletteRateLookup? rates = null)
    {
        PaletteContext context = Context();
        return PaletteCalculator.Compute(PaletteInterpreter.Interpret(query, context), context, rates ?? Rates);
    }

    [Fact]
    public void Compute_SinglePair_TotalAndOneLine()
    {
        PaletteComputation result = Compute("100 usd eur");
        Assert.Equal(QueryEvaluationStatus.Success, result.Status);
        Assert.Equal(Eur, result.Target);
        Assert.Equal(100 / 1.0968, result.Total!.Value, 9);
        PaletteLine line = Assert.Single(result.Lines);
        Assert.Equal(100, line.Amount);
        Assert.Equal(Usd, line.Currency);
        Assert.Equal(1 / 1.0968, line.Rate!.Value, 12);
        Assert.Equal(result.Total, line.Converted);
        Assert.Null(result.MissingCode);
    }

    [Fact]
    public void Compute_DefaultsApplied()
    {
        PaletteComputation result = Compute("100");
        Assert.Equal(Usd, result.Target);
        Assert.Equal(Eur, result.Lines[0].Currency);
        Assert.Equal(109.68, result.Total!.Value, 9);
    }

    [Fact]
    public void Compute_SameCurrency_RateOneWithoutLookup()
    {
        PaletteComputation result = Compute("100 usd", NoRates);
        Assert.Equal(QueryEvaluationStatus.Success, result.Status);
        Assert.Equal(100, result.Total);
        Assert.Equal(1, result.Lines[0].Rate);
    }

    [Fact]
    public void Compute_MixedCurrencies_TotalPlusOneLinePerTerm()
    {
        PaletteComputation result = Compute("100 usd + 50 eur in gbp");
        Assert.Equal(QueryEvaluationStatus.Success, result.Status);
        Assert.Equal(Gbp, result.Target);
        Assert.Equal(2, result.Lines.Count);
        Assert.Equal(100 * 0.8541 / 1.0968, result.Lines[0].Converted!.Value, 9);
        Assert.Equal(50 * 0.8541, result.Lines[1].Converted!.Value, 9);
        Assert.Equal(result.Lines[0].Converted!.Value + result.Lines[1].Converted!.Value, result.Total!.Value, 9);
    }

    [Fact]
    public void Compute_SubtractedTerm_Negative()
    {
        PaletteComputation result = Compute("100 eur - 10 eur in eur");
        Assert.Equal(90, result.Total);
    }

    [Fact]
    public void Compute_MissingRate_CodeAndEveryLine()
    {
        PaletteRateLookup rates = (from, to) => from == "EUR" ? null : Rate(from, to);
        PaletteComputation result = Compute("100 usd + 50 eur in gbp", rates);
        Assert.Equal(QueryEvaluationStatus.MissingRate, result.Status);
        Assert.Null(result.Total);
        Assert.Equal("EUR", result.MissingCode);
        Assert.Equal(2, result.Lines.Count);
        Assert.NotNull(result.Lines[0].Converted);
        Assert.Null(result.Lines[1].Rate);
        Assert.Null(result.Lines[1].Converted);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Compute_UnusableRate_IsMissing(double rate)
    {
        PaletteComputation result = Compute("100 usd eur", (_, _) => rate);
        Assert.Equal(QueryEvaluationStatus.MissingRate, result.Status);
        Assert.Equal("USD", result.MissingCode);
    }

    [Fact]
    public void Compute_HugeTotal_NotFinite()
    {
        PaletteComputation result = Compute("1000000000000 usd eur", (_, _) => double.MaxValue);
        Assert.Equal(QueryEvaluationStatus.NotFinite, result.Status);
        Assert.Null(result.Total);
    }

    [Theory]
    [InlineData("")]
    [InlineData("10/0")]
    public void Compute_NotAConversion_NoTerms(string query)
    {
        PaletteComputation result = Compute(query);
        Assert.Equal(QueryEvaluationStatus.NoTerms, result.Status);
        Assert.Empty(result.Lines);
    }

    [Fact]
    public void Compute_RateLookupReceivesCodes()
    {
        var calls = new List<(string, string)>();
        Compute("1 btc", (from, to) =>
        {
            calls.Add((from, to));
            return Rate(from, to);
        });
        Assert.Equal([("BTC", "USD")], calls);
    }
}
