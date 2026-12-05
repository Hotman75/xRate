using xRate.Presentation.Palette;

namespace xRate.Presentation.Tests.Palette;

public class PaletteTagTests
{
    [Fact]
    public void String_IsANeutralTagWithoutTooltip()
    {
        PaletteTag tag = "incl. 2% fee";

        Assert.Equal(new PaletteTag("incl. 2% fee", PaletteTagTone.Neutral, null), tag);
        Assert.Equal("incl. 2% fee", tag.ToString());
    }

    [Fact]
    public void From_KeepsTheOrder()
    {
        var tags = PaletteTag.From(["a", "b"]);

        Assert.Equal(["a", "b"], tags.Select(t => t.Text));
        Assert.All(tags, t => Assert.Equal(PaletteTagTone.Neutral, t.Tone));
    }
}
