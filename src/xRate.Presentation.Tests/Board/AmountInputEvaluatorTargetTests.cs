using System.Globalization;
using xRate.Presentation.Board;

namespace xRate.Presentation.Tests.Board;

/// <summary>Typed target read by <see cref="AmountInputEvaluator.EvaluateBoard"/> (docs/v2/RETOURS-TESTS.md §1.3, D3).</summary>
public class AmountInputEvaluatorTargetTests
{
    private static readonly DateOnly Today = new(2026, 11, 30);

    private static string? TargetOf(string text) =>
        AmountInputEvaluator.EvaluateBoard(text, CultureInfo.InvariantCulture, Today).Target?.Value;

    [Theory]
    [InlineData("150 eur usd", "USD")]
    [InlineData("150eur $", "USD")]
    [InlineData("150 EUR USD", "USD")]
    [InlineData("100 usd to jpy", "JPY")]
    [InlineData("100 usd + 50 gbp to jpy", "JPY")]
    [InlineData("20 usdt eur", "EUR")]
    public void Target_Read(string text, string expected) => Assert.Equal(expected, TargetOf(text));

    [Theory]
    [InlineData("")]
    [InlineData("100")]
    [InlineData("100 usd")]
    [InlineData("usd")]
    [InlineData("100+50")]
    [InlineData("100 usd usd")]
    [InlineData("100 to eur")]
    [InlineData("150 eur u")]
    [InlineData("150 eur us")]
    [InlineData("100 usd + 50 gbp")]
    public void NoTarget(string text) => Assert.Null(TargetOf(text));

    [Fact]
    public void Target_DoesNotChangeTheV1Reading()
    {
        var input = AmountInputEvaluator.EvaluateBoard("150 eur usd", CultureInfo.InvariantCulture, Today);
        var v1 = AmountInputEvaluator.EvaluateSource("150 eur usd", CultureInfo.InvariantCulture);

        Assert.Equal(v1, input.Source);
        Assert.Null(input.Query);
    }
}
