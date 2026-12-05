using xRate.Core.Widgets;

namespace xRate.Core.Tests.Widgets;

public class WidgetViewStateTests
{
    [Fact]
    public void Default_FirstFavoriteNotInverted()
    {
        Assert.Equal(new WidgetViewState(0, false), WidgetViewState.Default);
        Assert.Equal(default, WidgetViewState.Default);
    }

    [Theory]
    [InlineData(0, false, "pair=0;inverted=0")]
    [InlineData(3, true, "pair=3;inverted=1")]
    [InlineData(-4, false, "pair=0;inverted=0")]
    [InlineData(5000, true, "pair=999;inverted=1")]
    public void ToText_Format(int index, bool inverted, string expected)
    {
        Assert.Equal(expected, new WidgetViewState(index, inverted).ToText());
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(2, true)]
    [InlineData(999, false)]
    public void ToText_Parse_RoundTrip(int index, bool inverted)
    {
        var state = new WidgetViewState(index, inverted);

        Assert.Equal(state, WidgetViewState.Parse(state.ToText()));
    }

    [Theory]
    [InlineData("pair=2;inverted=1", 2, true)]
    [InlineData("inverted=true;pair=4", 4, true)]
    [InlineData(" PAIR = 1 ; Inverted = FALSE ", 1, false)]
    [InlineData("pair=3", 3, false)]
    [InlineData("inverted=1", 0, true)]
    [InlineData("pair=x;inverted=1", 0, true)]
    [InlineData("pair=2;inverted=maybe", 2, false)]
    [InlineData("pair=2;color=red", 2, false)]
    public void Parse_ReadsKnownKeys(string text, int index, bool inverted)
    {
        Assert.True(WidgetViewState.TryParse(text, out var state));
        Assert.Equal(new WidgetViewState(index, inverted), state);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("garbage")]
    [InlineData("pair=-1")]
    [InlineData("pair=1000")]
    [InlineData("pair=+2")]
    [InlineData("=1;inverted")]
    [InlineData("color=red")]
    public void Parse_Unreadable_Default(string? text)
    {
        Assert.False(WidgetViewState.TryParse(text, out var state));
        Assert.Equal(WidgetViewState.Default, state);
        Assert.Equal(WidgetViewState.Default, WidgetViewState.Parse(text));
    }

    [Fact]
    public void Parse_TooLong_Default()
    {
        string text = "pair=1;inverted=1;" + new string('x', 100);

        Assert.Equal(WidgetViewState.Default, WidgetViewState.Parse(text));
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(5, 0, 0)]
    [InlineData(2, 3, 2)]
    [InlineData(3, 3, 0)]
    [InlineData(7, 3, 1)]
    [InlineData(-2, 3, 0)]
    public void EffectiveIndex_WrapsByCount(int index, int count, int expected)
    {
        Assert.Equal(expected, new WidgetViewState(index, false).EffectiveIndex(count));
    }

    [Fact]
    public void Swapped_TogglesDirectionOnly()
    {
        var state = new WidgetViewState(2, false);

        Assert.Equal(new WidgetViewState(2, true), state.Swapped());
        Assert.Equal(state, state.Swapped().Swapped());
    }

    [Theory]
    [InlineData(0, 3, 1)]
    [InlineData(1, 3, 2)]
    [InlineData(2, 3, 0)]
    [InlineData(5, 3, 0)]   // 5 % 3 = 2 → next is 0
    [InlineData(0, 1, 0)]
    [InlineData(0, 0, 1)]   // unknown count: incremented
    [InlineData(999, 0, 0)] // past the bound: back to the first
    public void Next_WrapsAndKeepsDirection(int index, int count, int expected)
    {
        Assert.Equal(new WidgetViewState(expected, true), new WidgetViewState(index, true).Next(count));
    }
}
