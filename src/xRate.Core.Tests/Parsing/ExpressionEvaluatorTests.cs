using System.Globalization;
using xRate.Core.Helpers;
using xRate.Core.Parsing;

namespace xRate.Core.Tests.Parsing;

public class ExpressionEvaluatorTests
{
    private static readonly CultureInfo EnUs = CultureInfo.GetCultureInfo("en-US");

    [Theory]
    [InlineData("42", 42)]
    [InlineData("2+3*4", 14)]
    [InlineData("(1+2)*3", 9)]
    [InlineData("(1+2", 3)]
    [InlineData("((1+2)*(3", 9)]
    [InlineData("7/2", 3.5)]
    [InlineData("2^10", 1024)]
    [InlineData("2^3^2", 512)]   // right-associative
    [InlineData("-2^2", -4)]
    [InlineData("2^-1", 0.5)]
    [InlineData("-5", -5)]
    [InlineData("--5", 5)]
    [InlineData("+5", 5)]
    [InlineData("3*-2", -6)]
    [InlineData("0.1+0.2", 0.3)]
    [InlineData("10 × 3 ÷ 2", 15)]
    [InlineData("１０＋５", 15)]
    public void Arithmetic_IsEvaluated(string expression, double expected)
    {
        var result = ExpressionEvaluator.Evaluate(expression, EnUs);
        Assert.Equal(EvaluationStatus.Success, result.Status);
        Assert.Equal(expected, result.Value, precision: 10);
    }

    [Theory]
    [InlineData("10+5%", 10.5)]       // A + B% = A + A*B/100
    [InlineData("100 + 10%", 110)]
    [InlineData("100 - 10%", 90)]
    [InlineData("2*10+5%", 20.5)]     // A = number typed right before the operator
    [InlineData("1+2+3%", 3.06)]
    [InlineData("1+2%+3%", 1.05)]     // the 2nd rule applies to the remainder
    [InlineData("50%", 0.5)]
    [InlineData("200*10%", 20)]
    [InlineData("-5+10%", -4.5)]
    [InlineData("(100)+10%", 100.1)]  // ')' is not a number: B/100
    public void Percent_KeepsHistoricalSemantics(string expression, double expected)
    {
        var result = ExpressionEvaluator.Evaluate(expression, EnUs);
        Assert.Equal(EvaluationStatus.Success, result.Status);
        Assert.Equal(expected, result.Value, precision: 10);
    }

    [Theory]
    [InlineData("1 234,5 + 0,5", "fr-FR", 1235)]
    [InlineData("1.234,5 * 2", "de-DE", 2469)]
    [InlineData("1'000.5 - 0.5", "de-CH", 1000)]
    [InlineData("1,234 + 1", "en-US", 1235)]
    [InlineData("1,234 + 1", "fr-FR", 2.234)]
    [InlineData("10,5+5%", "pt-BR", 11.025)]
    public void Numbers_AreReadInCulture(string expression, string culture, double expected)
    {
        var result = ExpressionEvaluator.Evaluate(expression, CultureInfo.GetCultureInfo(culture));
        Assert.Equal(EvaluationStatus.Success, result.Status);
        Assert.Equal(expected, result.Value, precision: 10);
    }

    [Theory]
    [InlineData("10/0", EvaluationStatus.DivisionByZero)]
    [InlineData("0/0", EvaluationStatus.DivisionByZero)]
    [InlineData("1/(2-2)", EvaluationStatus.DivisionByZero)]
    [InlineData("", EvaluationStatus.Empty)]
    [InlineData("   ", EvaluationStatus.Empty)]
    [InlineData("10 +", EvaluationStatus.SyntaxError)]
    [InlineData("10 *", EvaluationStatus.SyntaxError)]
    [InlineData("()", EvaluationStatus.SyntaxError)]
    [InlineData("1)+(2", EvaluationStatus.SyntaxError)]
    [InlineData("2(3)", EvaluationStatus.SyntaxError)]
    [InlineData("10%%", EvaluationStatus.SyntaxError)]
    [InlineData("(50)%", EvaluationStatus.SyntaxError)]
    [InlineData("abc", EvaluationStatus.SyntaxError)]
    [InlineData("1,2,3", EvaluationStatus.InvalidNumber)]
    [InlineData("(-8)^0.5", EvaluationStatus.NotFinite)]
    [InlineData("10^400", EvaluationStatus.NotFinite)]
    [InlineData("99999999999999999999^2", EvaluationStatus.NotFinite)]
    public void Errors_AreReported(string expression, EvaluationStatus expected)
    {
        var result = ExpressionEvaluator.Evaluate(expression, EnUs);
        Assert.Equal(expected, result.Status);
        Assert.Equal(0, result.Value);
    }

    [Fact]
    public void HugeLiteral_IsNotFinite()
    {
        var result = ExpressionEvaluator.Evaluate(new string('9', 40) + "*2", EnUs);
        Assert.Equal(EvaluationStatus.NotFinite, result.Status);
    }

    [Fact]
    public void DeepNesting_IsRejectedWithoutStackOverflow()
    {
        string deep = new string('(', 10_000) + "1";
        Assert.Equal(EvaluationStatus.SyntaxError, ExpressionEvaluator.Evaluate(deep, EnUs).Status);

        string deepUnary = new string('-', 10_000) + "1";
        Assert.Equal(EvaluationStatus.SyntaxError, ExpressionEvaluator.Evaluate(deepUnary, EnUs).Status);
    }
}
