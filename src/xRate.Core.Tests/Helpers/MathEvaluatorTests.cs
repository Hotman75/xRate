using xRate.Core.Helpers;

namespace xRate.Core.Tests.Helpers;

public class MathEvaluatorTests
{
    [Theory]
    [InlineData("42", 42)]
    [InlineData("2+3*4", 14)]
    [InlineData("(1+2)*3", 9)]
    [InlineData("(1+2", 3)]
    [InlineData("10.5/2", 5.25)]
    [InlineData("1,5 + 1", 2.5)]
    [InlineData("1 000 + 1", 1001)]
    [InlineData("-5", -5)]
    [InlineData("50%", 0.5)]
    [InlineData("100 + 10%", 110)]
    [InlineData("100 - 10%", 90)]
    public void ValidExpression_IsEvaluated(string expression, double expected)
    {
        Assert.True(MathEvaluator.TryEvaluate(expression, out double result));
        Assert.Equal(expected, result, precision: 10);
    }

    [Theory]
    [InlineData("10/0")]
    [InlineData("0/0")]
    [InlineData("10.5/0")]
    public void DivisionByZero_IsInvalid(string expression)
    {
        Assert.False(MathEvaluator.TryEvaluate(expression, out double result));
        Assert.Equal(0, result);
    }

    [Theory]
    [InlineData("10 +", 10)]
    [InlineData("10 *", 10)]
    [InlineData("7,5 -", 7.5)]
    public void IncompleteExpressionWhileTyping_FallsBackToFirstNumber(string expression, double expected)
    {
        Assert.True(MathEvaluator.TryEvaluate(expression, out double result));
        Assert.Equal(expected, result, precision: 10);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    public void EmptyOrNonNumeric_IsInvalid(string expression)
    {
        Assert.False(MathEvaluator.TryEvaluate(expression, out _));
    }
}
