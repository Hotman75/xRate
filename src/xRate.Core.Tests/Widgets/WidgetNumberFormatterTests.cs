using System.Globalization;
using xRate.Core.Charting;
using xRate.Core.Widgets;
using static xRate.Core.Tests.Widgets.WidgetTestData;

namespace xRate.Core.Tests.Widgets;

public class WidgetNumberFormatterTests
{
    [Theory]
    [InlineData("fr-FR", 2142851.0, "2 142 851")]
    [InlineData("en-US", 2142851.0, "2,142,851")]
    [InlineData("ja-JP", 2142851.0, "2,142,851")]
    [InlineData("fr-FR", 1525.4, "1 525")]
    [InlineData("en-US", 164.25, "164.25")]
    [InlineData("fr-FR", 164.25, "164,25")]
    [InlineData("fr-FR", 1.0969, "1,0969")]
    [InlineData("ja-JP", 1.0969, "1.0969")]
    [InlineData("fr-FR", 0.0003857, "0,0003857")]
    [InlineData("en-US", 0.00002134, "0.00002134")]
    [InlineData("en-US", -1234.6, "-1,235")]
    public void Value_DecimalsDependOnMagnitude(string culture, double value, string expected)
    {
        Assert.Equal(expected, Spaces(WidgetNumberFormatter.Value(value, CultureInfo.GetCultureInfo(culture))));
    }

    [Theory]
    [InlineData("fr-FR")]
    [InlineData("en-US")]
    [InlineData("ja-JP")]
    public void Value_LargeNumber_NoUselessDecimals(string culture)
    {
        var info = CultureInfo.GetCultureInfo(culture);

        Assert.DoesNotContain(info.NumberFormat.NumberDecimalSeparator, WidgetNumberFormatter.Value(2142851.0, info));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Value_UnknownOrInvalid_Dash(double? value)
    {
        Assert.Equal(WidgetNumberFormatter.Unknown, WidgetNumberFormatter.Value(value, English));
    }

    [Theory]
    [InlineData("fr-FR", 1.0, "1")]
    [InlineData("fr-FR", 12.5, "12,50")]
    [InlineData("en-US", 1000.0, "1,000")]
    [InlineData("ja-JP", 2500.75, "2,500.75")]
    public void Amount_WholeWithoutDecimals_OtherwiseTwo(string culture, double amount, string expected)
    {
        Assert.Equal(expected, Spaces(WidgetNumberFormatter.Amount(amount, CultureInfo.GetCultureInfo(culture))));
    }

    [Theory]
    [InlineData("fr-FR", 0.4, "0,4 %")]
    [InlineData("fr-FR", -1.24, "1,2 %")]
    [InlineData("en-US", -1.2, "1.2%")]
    [InlineData("ja-JP", 12.34, "12.3%")]
    [InlineData("en-US", 0.0, "0.0%")]
    public void Percent_NoSign_OneDecimal(string culture, double change, string expected)
    {
        Assert.Equal(expected, Spaces(WidgetNumberFormatter.Percent(change, CultureInfo.GetCultureInfo(culture))));
    }

    [Theory]
    [InlineData(TrendDirection.Up, "up", "▲", "Good")]
    [InlineData(TrendDirection.Down, "down", "▼", "Attention")]
    [InlineData(TrendDirection.Flat, "flat", "", "Default")]
    public void Direction_TrendArrowColor(TrendDirection direction, string trend, string arrow, string color)
    {
        Assert.Equal(trend, WidgetNumberFormatter.Trend(direction));
        Assert.Equal(arrow, WidgetNumberFormatter.Arrow(direction));
        Assert.Equal(color, WidgetNumberFormatter.Color(direction));
    }
}
