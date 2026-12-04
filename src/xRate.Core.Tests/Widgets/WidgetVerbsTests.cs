using System.Text.Json;
using xRate.Core.Widgets;

namespace xRate.Core.Tests.Widgets;

public class WidgetVerbsTests
{
    [Fact]
    public void Verbs_Values()
    {
        Assert.Equal("refresh", WidgetVerbs.Refresh);
        Assert.Equal("open", WidgetVerbs.Open);
    }

    [Theory]
    [InlineData(WidgetSize.Small)]
    [InlineData(WidgetSize.Medium)]
    [InlineData(WidgetSize.Large)]
    public void Templates_UseOnlyKnownVerbs_AndBothOfThem(WidgetSize size)
    {
        var verbs = SelectActions(size).Select(a => a.GetProperty("verb").GetString()).ToHashSet();

        Assert.Equal(new HashSet<string?> { WidgetVerbs.Refresh, WidgetVerbs.Open }, verbs);
    }

    [Theory]
    [InlineData(WidgetSize.Small)]
    [InlineData(WidgetSize.Medium)]
    public void Templates_RowOpenAction_SendsPair(WidgetSize size)
    {
        Assert.Contains(SelectActions(size), a =>
            a.GetProperty("verb").GetString() == WidgetVerbs.Open
            && a.TryGetProperty("data", out var data)
            && data.GetProperty("pair").GetString() == "${pair}");
    }

    [Theory]
    [InlineData(WidgetSize.Small)]
    [InlineData(WidgetSize.Medium)]
    public void Templates_EveryActionIsExecute(WidgetSize size)
    {
        // Action.Submit / OpenUrl ne sont pas transmis au fournisseur de widgets.
        Assert.All(SelectActions(size), a => Assert.Equal("Action.Execute", a.GetProperty("type").GetString()));
    }

    private static List<JsonElement> SelectActions(WidgetSize size)
    {
        using var doc = JsonDocument.Parse(WidgetTemplates.Get(size));
        return [.. JsonWalker.Find(doc.RootElement, "selectAction").Select(a => a.Clone())];
    }
}
