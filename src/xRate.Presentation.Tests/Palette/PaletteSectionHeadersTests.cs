using xRate.Presentation.Palette;

namespace xRate.Presentation.Tests.Palette;

/// <summary>Section headers inserted before runs of rows.</summary>
public class PaletteSectionHeadersTests
{
    private static PaletteRow Row(string? section) =>
        new(PaletteRowKind.Info, "Row", string.Empty, null, PaletteActions.None, [], []) { Section = section };

    [Fact]
    public void Before_HeaderAtEachSectionChange_NoDuplicateInsideARun()
    {
        Assert.Equal(
            ["Favorites", null, "Examples", null, "Tools"],
            PaletteSectionHeaders.Before([Row("Favorites"), Row("Favorites"), Row("Examples"), Row("Examples"), Row("Tools")]));
    }

    [Fact]
    public void Before_UntitledRows_NoHeader()
    {
        Assert.Equal(
            [null, null, "Tools", null],
            PaletteSectionHeaders.Before([Row(null), Row(string.Empty), Row("Tools"), Row("Tools")]));
    }

    [Fact]
    public void Before_SectionAfterUntitledRun_HeaderAgain_NoTrailingHeader()
    {
        IReadOnlyList<string?> headers = PaletteSectionHeaders.Before([Row("Tools"), Row(null), Row("Tools")]);
        Assert.Equal(["Tools", null, "Tools"], headers);
        Assert.Equal(3, headers.Count); // one entry per row: never a header after the last row
    }

    [Fact]
    public void Before_NoRows_Empty()
    {
        Assert.Empty(PaletteSectionHeaders.Before([]));
    }
}
