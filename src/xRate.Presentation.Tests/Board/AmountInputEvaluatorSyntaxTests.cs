using System.Globalization;
using xRate.Presentation.Board;

namespace xRate.Presentation.Tests.Board;

/// <summary>
/// 2.1 syntax in the source amount (<see cref="AmountInputEvaluator.EvaluateBoard"/>): several targets degrade to the
/// first one without error, magnitudes and a leading percentage are read by the parser, v1 inputs are unchanged.
/// </summary>
public class AmountInputEvaluatorSyntaxTests
{
    private static readonly DateOnly Today = new(2026, 12, 5);
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    private static BoardInput Evaluate(string text, CultureInfo? culture = null) =>
        AmountInputEvaluator.EvaluateBoard(text, culture ?? Invariant, Today);

    [Theory]
    [InlineData("100 usd to eur, gbp", 100, "USD", "EUR")]
    [InlineData("100 usd in eur gbp", 100, "USD", "EUR")]
    [InlineData("100 usd -> eur/gbp", 100, "USD", "EUR")]
    [InlineData("100 eur to usd,gbp", 100, "EUR", "USD")]
    [InlineData("15€$¥£", 15, "EUR", "USD")]
    public void SeveralTargets_UseTheFirst_WithoutError(string text, double amount, string source, string target)
    {
        BoardInput input = Evaluate(text);

        Assert.Equal(BoardInputError.None, input.Source.Error);
        Assert.Equal(amount, input.Source.Amount);
        Assert.Equal(source, input.Source.Currency);
        Assert.Equal(target, input.Target?.Value);
        Assert.Null(input.Query);
    }

    [Fact]
    public void SeveralTargets_OfAMultiCurrencyTotal_UseTheFirst()
    {
        BoardInput input = Evaluate("100 usd + 50 gbp to eur, jpy");

        Assert.Equal(BoardInputError.None, input.Source.Error);
        Assert.NotNull(input.Query);
        Assert.Equal("EUR", input.Target?.Value);
    }

    [Theory]
    [InlineData("2k eur", 2000, "EUR")]
    [InlineData("1.5m usd", 1_500_000, "USD")]
    [InlineData("2k", 2000, null)]
    [InlineData("15% of 200 eur", 30, "EUR")]
    [InlineData("15%200eur", 30, "EUR")]
    [InlineData("15% of 200", 30, null)]
    public void MagnitudesAndPercentOf_AreReadByTheParser(string text, double amount, string? currency)
    {
        BoardInput input = Evaluate(text);

        Assert.Equal(BoardInputError.None, input.Source.Error);
        Assert.Equal(amount, input.Source.Amount!.Value, 9);
        Assert.Equal(currency, input.Source.Currency);
        Assert.Null(input.Target);
    }

    [Fact]
    public void Magnitude_WithSeveralTargets_KeepsTheFirstTarget()
    {
        BoardInput input = Evaluate("2k eur to usd, gbp");

        Assert.Equal(2000, input.Source.Amount);
        Assert.Equal("EUR", input.Source.Currency);
        Assert.Equal("USD", input.Target?.Value);
    }

    [Fact]
    public void Magnitude_FollowsTheCulture()
    {
        BoardInput input = Evaluate("1,5m usd", French);

        Assert.Equal(1_500_000, input.Source.Amount);
        Assert.Equal("USD", input.Source.Currency);
    }

    [Theory]
    [InlineData("100")]
    [InlineData("100 usd")]
    [InlineData("100+50")]
    [InlineData("100/3")]
    [InlineData("usd")]
    [InlineData("150 eur usd")]
    [InlineData("100 to eur")]
    [InlineData("$12.50")]
    public void V1Inputs_KeepTheirV1Reading(string text)
    {
        Assert.Equal(AmountInputEvaluator.EvaluateSource(text, Invariant), Evaluate(text).Source);
    }

    [Theory]
    [InlineData("1.234", "en-US")]
    [InlineData("1,234", "en-US")]
    [InlineData("1 234", "en-US")]
    [InlineData("1.234 eur", "en-US")]
    [InlineData("1,234 usd", "en-US")]
    [InlineData("1.234", "fr-FR")]
    [InlineData("1,234", "fr-FR")]
    [InlineData("1 234", "fr-FR")]
    [InlineData("1 234 eur", "fr-FR")]
    [InlineData("1.234,5 eur", "fr-FR")]
    public void GroupedOrDecimalNumbers_KeepTheirV1Reading(string text, string culture)
    {
        CultureInfo info = CultureInfo.GetCultureInfo(culture);

        Assert.Equal(AmountInputEvaluator.EvaluateSource(text, info), Evaluate(text, info).Source);
    }

    [Theory]
    [InlineData("2k eur", true)]
    [InlineData("1.5 m usd", true)]
    [InlineData("2K", true)]
    [InlineData("15% of 200 eur", true)]
    [InlineData(" 15 % 200", true)]
    [InlineData("1.234", false)]
    [InlineData("1 234 eur", false)]
    [InlineData("100 mxn", false)]
    [InlineData("5mxn", false)]
    [InlineData("100 eur + 20%", false)]
    public void OnlyParserReads_KmMagnitudeOrLeadingPercent(string text, bool expected) =>
        Assert.Equal(expected, QueryAmountReading.OnlyParserReads(text));
}
