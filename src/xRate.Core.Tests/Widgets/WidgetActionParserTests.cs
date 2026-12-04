using xRate.Core.Widgets;

namespace xRate.Core.Tests.Widgets;

public class WidgetActionParserTests
{
    [Theory]
    [InlineData("refresh", null)]
    [InlineData("Refresh", "{\"pair\":\"EURUSD\"}")]
    [InlineData(" refresh ", "not json")]
    public void Refresh_DataIgnored(string verb, string? data)
    {
        Assert.Equal(new WidgetAction(WidgetActionKind.Refresh, null, null), WidgetActionParser.Parse(verb, data, "EUR"));
    }

    [Theory]
    [InlineData("{\"base\":\"EUR\",\"quote\":\"USD\"}", "EUR", "USD")]
    [InlineData("{\"base\":\"gbp\",\"quote\":\"jpy\",\"pair\":\"GBPJPY\"}", "GBP", "JPY")]
    [InlineData("{\"Base\":\"EUR\",\"Quote\":\"USDT\"}", "EUR", "USDT")]
    [InlineData("{\"quote\":\"USD\"}", "CHF", "USD")]                 // base from the current source
    [InlineData("{\"pair\":\"CHFUSDT\"}", "CHF", "USDT")]             // legacy data: quote deduced from the pair
    [InlineData("{\"base\":\"EUR\"}", "EUR", null)]                   // card click
    [InlineData("{}", "CHF", null)]
    [InlineData("null", "CHF", null)]
    [InlineData(null, "CHF", null)]
    [InlineData("", "CHF", null)]
    [InlineData("{\"base\":\"EUR\",\"quote\":\"EUR\"}", "EUR", null)] // same currency: source only
    [InlineData("{\"base\":\"EUR\",\"quote\":\"USD\",\"extra\":1}", "EUR", "USD")]
    public void Open_ReadsBaseAndQuote(string? data, string expectedBase, string? expectedQuote)
    {
        var action = WidgetActionParser.Parse("open", data, "chf");

        Assert.Equal(new WidgetAction(WidgetActionKind.Open, expectedBase, expectedQuote), action);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{\"base\":\"EUR\"")]
    [InlineData("[1,2]")]
    [InlineData("\"EURUSD\"")]
    [InlineData("{\"base\":5}")]
    [InlineData("{\"base\":\"E1\",\"quote\":\"USD\"}")]
    [InlineData("{\"base\":\"EUR\",\"quote\":\"U\"}")]
    [InlineData("{\"pair\":\"GBPUSD\"}")]                             // pair of another base than the source
    [InlineData("{\"pair\":\"CHF\"}")]
    public void Open_InvalidData_None(string data)
    {
        Assert.Equal(default, WidgetActionParser.Parse("open", data, "CHF"));
    }

    [Fact]
    public void Open_NoDataAndInvalidSource_None()
    {
        Assert.Equal(WidgetActionKind.None, WidgetActionParser.Parse("open", null, "").Kind);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("delete")]
    [InlineData("openPair")]
    public void UnknownVerb_None(string? verb)
    {
        Assert.Equal(new WidgetAction(WidgetActionKind.None, null, null),
            WidgetActionParser.Parse(verb, "{\"base\":\"EUR\",\"quote\":\"USD\"}", "EUR"));
    }
}
