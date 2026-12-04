using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using xRate.Core.Widgets;
using static xRate.Core.Tests.Widgets.WidgetTestData;

namespace xRate.Core.Tests.Widgets;

public class WidgetJsonContextTests
{
    [Fact]
    public void Context_ProvidesSourceGeneratedTypeInfo()
    {
        // Métadonnées générées à la compilation : aucun recours au résolveur par réflexion.
        var options = new JsonSerializerOptions { TypeInfoResolver = WidgetJsonContext.Default };

        Assert.NotNull(WidgetJsonContext.Default.WidgetCardData);
        Assert.NotNull(WidgetJsonContext.Default.GetTypeInfo(typeof(WidgetRowData)));
        Assert.NotNull(WidgetJsonContext.Default.GetTypeInfo(typeof(IReadOnlyList<WidgetRowData>)));
        Assert.IsNotType<DefaultJsonTypeInfoResolver>(WidgetJsonContext.Default.Options.TypeInfoResolver);
        Assert.NotNull(options.GetTypeInfo(typeof(WidgetCardData)));
    }

    [Fact]
    public void ToJson_CamelCaseCompact()
    {
        var data = WidgetDataBuilder.Build(Input(WidgetSize.Small), English, null);
        string json = WidgetDataBuilder.ToJson(data);

        Assert.DoesNotContain("\n", json);
        Assert.StartsWith("{\"size\":\"small\",\"baseCode\":\"EUR\",\"baseLabel\":\"1 EUR\",\"equalsText\":\"equals\",\"hasRows\":true,", json);
        Assert.Contains("\"rows\":[{\"code\":\"USD\",\"name\":\"US dollar\",\"pair\":\"EURUSD\",\"value\":\"1.0969\",", json);
        Assert.Contains("\"footerShort\":", json);
    }

    [Fact]
    public void ToJson_RoundTrip()
    {
        var data = WidgetDataBuilder.Build(Input(WidgetSize.Large), French, null);

        var back = JsonSerializer.Deserialize(WidgetDataBuilder.ToJson(data), WidgetJsonContext.Default.WidgetCardData);

        Assert.NotNull(back);
        Assert.Equal(data.Footer, back.Footer);
        Assert.Equal(data.Rows, back.Rows);
        Assert.Equal(data with { Rows = back.Rows }, back);
    }

    [Fact]
    public void ToJson_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => WidgetDataBuilder.ToJson(null!));
    }
}
