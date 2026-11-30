using System.Globalization;
using xRate.Presentation.Board;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.Tests.Formatting;

public class RoundTripAmountFormatterTests
{
    [Theory]
    [InlineData(17.5, "17.5")]
    [InlineData(100, "100")]
    [InlineData(0.00001, "0.00001")]
    [InlineData(0.000015, "0.000015")]
    [InlineData(1e20, "100000000000000000000")]
    [InlineData(-0.00002, "-0.00002")]
    public void Format_FixedNotation_Invariant(double amount, string expected) =>
        Assert.Equal(expected, RoundTripAmountFormatter.Format(amount, CultureInfo.InvariantCulture));

    [Fact]
    public void Format_UsesCultureDecimalSeparator_NoGrouping() =>
        Assert.Equal("1234567,125", RoundTripAmountFormatter.Format(1234567.125, CultureInfo.GetCultureInfo("fr-FR")));

    [Theory]
    [InlineData("en-US")]
    [InlineData("fr-FR")]
    [InlineData("de-DE")]
    public void Format_IsReadBackByRowEvaluator(string cultureName)
    {
        var culture = CultureInfo.GetCultureInfo(cultureName);
        double[] amounts = [85.125, 1.0 / 3, 0.00001, 0.000012345678, 123456789.12345, 999_999_999_999];

        foreach (double amount in amounts)
        {
            string text = RoundTripAmountFormatter.Format(amount, culture);
            double? read = AmountInputEvaluator.EvaluateRow(text, culture);
            Assert.NotNull(read);
            Assert.Equal(amount, read!.Value, Math.Abs(amount) * 1e-15);
        }
    }
}
