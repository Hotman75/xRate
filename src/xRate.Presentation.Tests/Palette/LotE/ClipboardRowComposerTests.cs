using xRate.Presentation.Palette;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette.LotE;

/// <summary>Lot E (E8) : presse-papiers sans requête.</summary>
public class ClipboardRowComposerTests
{
    [Fact]
    public void Empty_SingleInfoRow()
    {
        PaletteRow row = Assert.Single(ClipboardRowComposer.Empty(Context()));

        Assert.Equal(PaletteRowKind.Info, row.Kind);
        Assert.Equal("Nothing to convert", row.Title);
        Assert.Equal("The clipboard doesn't contain an amount.", row.Subtitle);
        Assert.Equal(PaletteActionKind.None, row.Primary.Kind);
        Assert.NotEmpty(row.More);
    }
}
