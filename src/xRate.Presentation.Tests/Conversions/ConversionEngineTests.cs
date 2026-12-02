using System.Globalization;
using xRate.Core.Currencies;
using xRate.Core.Settings;
using xRate.Presentation.Board;
using xRate.Presentation.Conversions;
using xRate.Presentation.Palette;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using static xRate.Presentation.Tests.Conversions.ConversionTestContext;

namespace xRate.Presentation.Tests.Conversions;

/// <summary>Phase 7b §2.3/§2.4 : moteur de conversion hors tableau (défauts, frais, taux perso, date).</summary>
public class ConversionEngineTests
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private readonly ConversionTestContext _ctx = new();

    [Fact]
    public async Task BareAmount_UsesTheDefaults()
    {
        ConversionOutcome outcome = await _ctx.ConvertAsync("100");

        Assert.True(outcome.IsSuccess);
        Assert.Equal(92, outcome.Total!.Value, 9);
        Assert.Equal("EUR", outcome.Target!.Value.Value);
        Assert.Equal("USD", outcome.Source!.Value.Value);
        Assert.Equal(100, outcome.Amount);
        Assert.Equal(0.92, outcome.Rate!.Value, 9);
        Assert.Equal("100", outcome.Expression);
        Assert.Null(outcome.AsOf);
        Assert.Equal(new DateOnly(2026, 11, 30), outcome.RatesDate);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task EmptyText_IsEmpty(string? text)
    {
        ConversionOutcome outcome = await _ctx.Engine.ConvertAsync(text, TestContext.Current.CancellationToken);

        Assert.True(outcome.IsEmpty);
        Assert.False(outcome.IsSuccess);
    }

    [Fact]
    public async Task MixedCurrencies_HaveNoSingleSource()
    {
        ConversionOutcome outcome = await _ctx.ConvertAsync("100 usd + 50 gbp to eur");

        Assert.True(outcome.IsSuccess);
        Assert.Equal(92 + 58, outcome.Total!.Value, 9);
        Assert.Null(outcome.Source);
        Assert.Null(outcome.Rate);
        Assert.Equal(2, outcome.Lines.Count);
        Assert.Equal("100.00 USD + 50.00 GBP = 150.00 EUR", ConversionTexts.Equation(outcome, Inv));
    }

    [Fact]
    public async Task Fee_IsAppliedAndReported()
    {
        _ctx.Preferences.Current.Fees.Enabled = true;
        _ctx.Preferences.Current.Fees.Percent = 2.5;

        ConversionOutcome outcome = await _ctx.ConvertAsync("100 usd to eur");

        Assert.Equal(2.5, outcome.FeePercent);
        Assert.NotEqual(92, outcome.Total!.Value, 6);
        Assert.Contains("incl. 2.5% fee", ConversionTexts.Details(outcome, EnglishAppTexts.Instance, Inv), StringComparison.Ordinal);
    }

    [Fact]
    public async Task CustomRate_ReplacesTheMarketRate()
    {
        _ctx.Preferences.Current.CustomRates.Add(new CustomRatePreference { Base = "USD", Quote = "EUR", Rate = 0.5 });

        ConversionOutcome outcome = await _ctx.ConvertAsync("100 usd to eur");

        Assert.True(outcome.UsesCustomRate);
        Assert.Equal(50, outcome.Total!.Value, 9);
        Assert.Contains("custom rate", ConversionTexts.Details(outcome, EnglishAppTexts.Instance, Inv), StringComparison.Ordinal);
    }

    [Fact]
    public async Task DatedQuery_UsesHistoricalRates()
    {
        _ctx.Historical.Rates[FakeHistoricalRates.Key("USD", "EUR", March1)] = 0.9;

        ConversionOutcome outcome = await _ctx.ConvertAsync("100 usd to eur on 2024-03-01");

        Assert.True(outcome.IsSuccess);
        Assert.Equal(90, outcome.Total!.Value, 9);
        Assert.Equal(March1, outcome.AsOf);
        Assert.Null(outcome.RatesDate);
        Assert.Equal(March1, outcome.DisplayDate);
    }

    [Fact]
    public async Task DatedQuery_IgnoresCustomRate_KeepsFee()
    {
        _ctx.Historical.Rates[FakeHistoricalRates.Key("USD", "EUR", March1)] = 0.9;
        _ctx.Preferences.Current.CustomRates.Add(new CustomRatePreference { Base = "USD", Quote = "EUR", Rate = 0.5 });
        _ctx.Preferences.Current.Fees.Enabled = true;
        _ctx.Preferences.Current.Fees.Percent = 10;

        ConversionOutcome outcome = await _ctx.ConvertAsync("100 usd to eur on 2024-03-01");

        Assert.True(outcome.IsSuccess);
        Assert.False(outcome.UsesCustomRate);
        Assert.Equal(10, outcome.FeePercent);
        Assert.Equal(81, outcome.Total!.Value, 9);
    }

    [Fact]
    public async Task DatedQuery_MissingRate_IsADatedError()
    {
        ConversionOutcome outcome = await _ctx.ConvertAsync("100 usd to eur on 2024-03-01");

        Assert.Equal(PaletteErrorKind.MissingDatedRate, outcome.Error);
        Assert.Equal(March1, outcome.AsOf);
        Assert.NotNull(outcome.ErrorDetail);
    }

    [Fact]
    public async Task BoardDate_AppliesWhenTheTextHasNoClause()
    {
        _ctx.Historical.Rates[FakeHistoricalRates.Key("USD", "EUR", March1)] = 0.9;
        _ctx.Defaults = _ctx.Defaults with { AsOf = March1 };

        ConversionOutcome outcome = await _ctx.ConvertAsync("100");

        Assert.Equal(March1, outcome.AsOf);
        Assert.Equal(90, outcome.Total!.Value, 9);
    }

    [Fact]
    public async Task FutureDate_IsAnError()
    {
        ConversionOutcome outcome = await _ctx.ConvertAsync("100 usd to eur on 2030-01-01");

        Assert.Equal(PaletteErrorKind.DateInFuture, outcome.Error);
        Assert.Equal(EnglishAppTexts.Instance.DateInFuture, ConversionTexts.Error(outcome, EnglishAppTexts.Instance, Inv, _ctx.Engine.Today));
    }

    [Fact]
    public async Task UnreadableText_IsAnInvalidExpression()
    {
        ConversionOutcome outcome = await _ctx.ConvertAsync("hello world");

        Assert.False(outcome.IsSuccess);
        Assert.False(outcome.IsEmpty);
        Assert.Equal(EnglishAppTexts.Instance.InvalidExpression, ConversionTexts.Error(outcome, EnglishAppTexts.Instance, Inv, _ctx.Engine.Today));
    }

    [Fact]
    public void Defaults_FromBoard_UseTheSelectionElseTheFirstQuote()
    {
        Assert.Equal("USD", ConversionDefaults.FromBoard(BoardStates.Default("USD")).Target.Value);
        Assert.Equal("GBP", ConversionDefaults.FromBoard(BoardStates.Default("GBP")).Target.Value);
        Assert.Equal("USD", ConversionDefaults.FromBoard(BoardStates.Default()).Target.Value);
        Assert.Equal("EUR", ConversionDefaults.FromBoard(BoardStates.Default()).Source.Value);
        BoardState dated = BoardStates.Default() with { Context = BoardRateContext.None with { AsOf = March1 } };
        Assert.Equal(March1, ConversionDefaults.FromBoard(dated).AsOf);
    }

    [Fact]
    public void RateLine_ShowsTheRateAndTheDate()
    {
        var outcome = new ConversionOutcome
        {
            Expression = "100",
            Total = 92,
            Target = CurrencyCode.Parse("EUR"),
            Source = CurrencyCode.Parse("USD"),
            Amount = 100,
            Rate = 0.92,
            Lines = [],
            RatesDate = new DateOnly(2026, 12, 1),
        };

        string line = ConversionTexts.RateLine(outcome, EnglishAppTexts.Instance, Inv);

        Assert.StartsWith("Rate 0.92", line, StringComparison.Ordinal);
        Assert.EndsWith(ConversionDateFormatter.ShortDate(new DateOnly(2026, 12, 1), Inv), line, StringComparison.Ordinal);
    }
}
