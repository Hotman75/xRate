using System.Globalization;
using xRate.Core.Helpers;

namespace xRate.Core.Tests.Parsing;

public class MathEvaluatorCultureTests
{
    private static CultureInfo C(string name) => CultureInfo.GetCultureInfo(name);

    [Theory]
    [InlineData("en-US", "1,234.5 + 0.5", 1235)]
    [InlineData("fr-FR", "1 234,5 + 0,5", 1235)]
    [InlineData("de-DE", "1.234,5 + 0,5", 1235)]
    [InlineData("de-CH", "1’234.5 + 0.5", 1235)]
    [InlineData("pt-BR", "1.234,5 + 0,5", 1235)]
    [InlineData("ja-JP", "１，２３４．５＋０．５", 1235)]
    [InlineData("hi-IN", "1,00,000 + 1", 100001)]
    [InlineData("en-US", "100 + 10%", 110)]
    [InlineData("en-US", "2^3", 8)]
    [InlineData("en-US", "10 + 5 abc", 15)]     // stops at the first character outside the expression
    public void CultureOverload_EvaluatesInCulture(string culture, string expression, double expected)
    {
        Assert.True(MathEvaluator.TryEvaluate(expression, C(culture), out double result));
        Assert.Equal(expected, result, precision: 10);
    }

    [Theory]
    [InlineData("en-US", "10 +", 10)]
    [InlineData("fr-FR", "7,5 -", 7.5)]
    [InlineData("en-US", "1,234 *", 1234)]
    [InlineData("fr-FR", "1 234,5 *", 1234.5)]
    [InlineData("en-US", "-3 *", -3)]
    [InlineData("en-US", "(1+2))", 1)]
    public void CultureOverload_IncompleteExpression_FallsBackToFirstNumber(string culture, string expression, double expected)
    {
        Assert.True(MathEvaluator.TryEvaluate(expression, C(culture), out double result));
        Assert.Equal(expected, result, precision: 10);
    }

    [Theory]
    [InlineData("10/0")]
    [InlineData("0/0")]
    [InlineData("(-8)^0.5")]
    [InlineData("10^400")]
    [InlineData("")]
    [InlineData("abc")]
    public void CultureOverload_Invalid_ReturnsFalse(string expression)
    {
        Assert.False(MathEvaluator.TryEvaluate(expression, C("en-US"), out double result));
        Assert.Equal(0, result);
    }

    [Theory]
    [InlineData("10+5%", 10.5)]
    [InlineData("2*10+5%", 20.5)]
    [InlineData("1,234.56", 1234.56)]
    [InlineData("1.234,56", 1234.56)]
    [InlineData("0.1+0.2", 0.3)]
    public void LegacyOverload_KeepsHistoricalBehaviour(string expression, double expected)
    {
        Assert.True(MathEvaluator.TryEvaluate(expression, out double result));
        Assert.Equal(expected, result, precision: 10);
    }

    [Fact]
    public void LegacyOverload_StopsAtCaret()
    {
        // The historical character set does not include '^': "2^3" reads as "2".
        Assert.True(MathEvaluator.TryEvaluate("2^3", out double result));
        Assert.Equal(2, result);
    }
}
