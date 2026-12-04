using xRate.Presentation.Board;

namespace xRate.Presentation.Tests.Board;

/// <summary>Keystroke rule of the provisional temporary currency (docs/v2/RETOURS-TESTS.md D4).</summary>
public class TypedTargetRuleTests
{
    [Theory]
    [InlineData("150 eur usd", "150 eur usdt")]
    [InlineData("150 eur usd", "150 eur usd")]
    [InlineData("150 eur usd", "150 EUR USD ")]
    [InlineData("150 eur kr", "150 eur krw")]
    [InlineData("150 eur dollar", "150 eur dollar canadien")]
    public void Extends_True(string previous, string current) => Assert.True(TypedTargetRule.Extends(previous, current));

    [Theory]
    [InlineData("150 eur usdt", "150 eur usd")]
    [InlineData("150 eur usd", "200 eur usd")]
    [InlineData("150 eur usd", "")]
    [InlineData(null, "150 eur usd")]
    [InlineData("150 eur usd", null)]
    public void Extends_False(string? previous, string? current) => Assert.False(TypedTargetRule.Extends(previous, current));
}
