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
        Assert.Equal("swap", WidgetVerbs.Swap);
        Assert.Equal("next", WidgetVerbs.Next);
    }

    [Theory]
    [InlineData(WidgetSize.Medium)]
    [InlineData(WidgetSize.Large)]
    public void Templates_UseOnlyKnownVerbs_AndBothOfThem(WidgetSize size)
    {
        var verbs = SelectActions(size).Select(a => a.GetProperty("verb").GetString()).ToHashSet();

        Assert.Equal(new HashSet<string?> { WidgetVerbs.Refresh, WidgetVerbs.Open }, verbs);
    }

    [Fact]
    public void SmallTemplate_AlsoUsesSwapAndNext()
    {
        var verbs = SelectActions(WidgetSize.Small).Select(a => a.GetProperty("verb").GetString()).ToHashSet();

        Assert.Equal(new HashSet<string?> { WidgetVerbs.Refresh, WidgetVerbs.Open, WidgetVerbs.Swap, WidgetVerbs.Next }, verbs);
    }

    [Theory]
    [InlineData("swap", "${$root.swapState}")]
    [InlineData("next", "${$root.nextState}")]
    public void SmallTemplate_StateActions_SendTargetState(string verb, string expectedState)
    {
        Assert.Contains(SelectActions(WidgetSize.Small), a =>
            a.GetProperty("verb").GetString() == verb
            && a.TryGetProperty("data", out var data)
            && data.GetProperty("state").GetString() == expectedState);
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

    [Fact]
    public void SmallTemplate_RowOpenAction_SendsThePairAsShown()
    {
        // Inverted small card: the row opens favorite → source (OpenBase / OpenQuote), not the root source.
        Assert.Contains(SelectActions(WidgetSize.Small), a =>
            a.GetProperty("verb").GetString() == WidgetVerbs.Open
            && a.TryGetProperty("data", out var data)
            && data.GetProperty("base").GetString() == "${openBase}"
            && data.GetProperty("quote").GetString() == "${openQuote}");
    }

    [Theory]
    [InlineData(WidgetSize.Small)]
    [InlineData(WidgetSize.Medium)]
    public void Templates_EveryActionIsExecute(WidgetSize size)
    {
        // Action.Submit / OpenUrl are not forwarded to the widget provider.
        Assert.All(SelectActions(size), a => Assert.Equal("Action.Execute", a.GetProperty("type").GetString()));
    }

    private static List<JsonElement> SelectActions(WidgetSize size)
    {
        using var doc = JsonDocument.Parse(WidgetTemplates.Get(size));
        return [.. JsonWalker.Find(doc.RootElement, "selectAction").Select(a => a.Clone())];
    }
}
