using System.Text.Json;
using System.Text.RegularExpressions;
using xRate.Core.Widgets;
using static xRate.Core.Tests.Widgets.WidgetTestData;

namespace xRate.Core.Tests.Widgets;

public class WidgetTemplatesTests
{
    [Theory]
    [InlineData(WidgetSize.Small)]
    [InlineData(WidgetSize.Medium)]
    [InlineData(WidgetSize.Large)]
    public void Get_ValidAdaptiveCard15(WidgetSize size)
    {
        using var doc = JsonDocument.Parse(WidgetTemplates.Get(size));
        var root = doc.RootElement;

        Assert.Equal("AdaptiveCard", root.GetProperty("type").GetString());
        Assert.Equal("1.5", root.GetProperty("version").GetString());
        Assert.True(root.GetProperty("body").GetArrayLength() > 0);
    }

    [Fact]
    public void Get_SmallHasItsOwnTemplate_MediumAndLargeShareTheList()
    {
        Assert.NotEqual(WidgetTemplates.Get(WidgetSize.Small), WidgetTemplates.Get(WidgetSize.Medium));
        Assert.Equal(WidgetTemplates.Get(WidgetSize.Medium), WidgetTemplates.Get(WidgetSize.Large));
        Assert.Same(WidgetTemplates.Get(WidgetSize.Medium), WidgetTemplates.Get(WidgetSize.Medium));   // cache
    }

    [Fact]
    public void Get_UnknownSize_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => WidgetTemplates.Get((WidgetSize)42));
    }

    [Theory]
    [InlineData(WidgetSize.Small)]
    [InlineData(WidgetSize.Medium)]
    public void Get_BindingsMatchSerializedProperties(WidgetSize size)
    {
        // Each ${...} of the template must match a camelCase property of WidgetCardData / WidgetRowData.
        var data = WidgetDataBuilder.Build(Input(WidgetSize.Large), French, null);
        using var json = JsonDocument.Parse(WidgetDataBuilder.ToJson(data));
        var known = json.RootElement.EnumerateObject().Select(p => p.Name)
            .Concat(json.RootElement.GetProperty("rows")[0].EnumerateObject().Select(p => p.Name))
            .ToHashSet();

        using var template = JsonDocument.Parse(WidgetTemplates.Get(size));
        var used = JsonWalker.Strings(template.RootElement)
            .SelectMany(s => Regex.Matches(s, @"\$\{([^}]*)\}").Select(m => m.Groups[1].Value))
            .Select(e => Regex.Replace(e.Replace("$root.", ""), "'[^']*'", ""))
            .SelectMany(e => Regex.Matches(e, "[A-Za-z_][A-Za-z0-9_]*").Select(m => m.Value))
            .ToHashSet();

        Assert.NotEmpty(used);
        Assert.All(used, name => Assert.Contains(name, known));
    }

    [Theory]
    [InlineData(WidgetSize.Small)]
    [InlineData(WidgetSize.Medium)]
    public void Get_RefreshTooltipIsBound_NotHardCoded(WidgetSize size)
    {
        using var doc = JsonDocument.Parse(WidgetTemplates.Get(size));
        var refresh = JsonWalker.Find(doc.RootElement, "selectAction")
            .Single(a => a.GetProperty("verb").GetString() == WidgetVerbs.Refresh);

        Assert.Equal("${refreshText}", refresh.GetProperty("tooltip").GetString());
        Assert.DoesNotContain("\"Refresh\"", WidgetTemplates.Get(size));
    }

    [Theory]
    [InlineData(WidgetSize.Small)]
    [InlineData(WidgetSize.Medium)]
    public void Get_OpenActions_SendBaseAndQuote(WidgetSize size)
    {
        using var doc = JsonDocument.Parse(WidgetTemplates.Get(size));
        var opens = JsonWalker.Find(doc.RootElement, "selectAction")
            .Where(a => a.GetProperty("verb").GetString() == WidgetVerbs.Open)
            .ToList();

        // Card: no data (WidgetActionParser falls back to the current source); row: source and favorite, as shown on
        // the small card (inverted there when the card is inverted).
        (string expectedBase, string expectedQuote) = size == WidgetSize.Small
            ? ("${openBase}", "${openQuote}")
            : ("${$root.baseCode}", "${code}");
        Assert.Contains(opens, a => !a.TryGetProperty("data", out _));
        Assert.Contains(opens, a => a.TryGetProperty("data", out var d)
                                    && d.GetProperty("base").GetString() == expectedBase
                                    && d.GetProperty("quote").GetString() == expectedQuote);
    }

    [Fact]
    public void Get_SmallUsesShortFooter_ListUsesFullFooter()
    {
        Assert.Contains("${footerShort}", WidgetTemplates.Get(WidgetSize.Small));
        Assert.Contains("${footer}", WidgetTemplates.Get(WidgetSize.Medium));
    }
}
