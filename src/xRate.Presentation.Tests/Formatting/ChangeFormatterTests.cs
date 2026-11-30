using System.Globalization;
using xRate.Core.Charting;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.Tests.Formatting;

public class ChangeFormatterTests
{
    [Fact]
    public void Format_NoSign_OneDecimal_CulturePercent()
    {
        var en = CultureInfo.GetCultureInfo("en-US");
        var fr = CultureInfo.GetCultureInfo("fr-FR");
        Assert.Equal((0.004).ToString("P1", en), ChangeFormatter.Format(-0.4, en));
        Assert.Equal((0.018).ToString("P1", fr), ChangeFormatter.Format(1.8, fr));
        Assert.Equal(string.Empty, ChangeFormatter.Format(null, en));
    }

    [Theory]
    [InlineData(0.4, TrendDirection.Up)]
    [InlineData(-0.2, TrendDirection.Down)]
    [InlineData(0.005, TrendDirection.Flat)]
    [InlineData(null, TrendDirection.Flat)]
    [InlineData(double.NaN, TrendDirection.Flat)]
    public void DirectionOf_FollowsTrendTolerance(double? change, TrendDirection expected) =>
        Assert.Equal(expected, ChangeFormatter.DirectionOf(change));
}
