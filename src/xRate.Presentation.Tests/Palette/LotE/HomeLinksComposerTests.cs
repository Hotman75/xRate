using xRate.Presentation.Palette;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette.LotE;

/// <summary>Home links after the v1 rows; the tools get a subtitle.</summary>
public class HomeLinksComposerTests
{
    [Fact]
    public void Apply_HomeKept_LinksAppended()
    {
        IReadOnlyList<PaletteRow> home = ConversionRowComposer.Home(Context(), 1.0968);
        IReadOnlyList<PaletteRow> rows = HomeLinksComposer.Apply(home, Context());

        // Home rows unchanged except the subtitle of the "Favorites" tool.
        Assert.Equal(home.Count + 4, rows.Count);
        for (int i = 0; i < home.Count; i++)
        {
            Assert.Equal(home[i] with { Subtitle = rows[i].Subtitle }, rows[i]);
        }
        Assert.Equal(
            [PaletteActionKind.OpenClipboard, PaletteActionKind.OpenRecentConversions, PaletteActionKind.OpenAlerts, PaletteActionKind.OpenFees],
            rows.Skip(home.Count).Select(r => r.Primary.Kind));
        Assert.Equal(["Convert clipboard", "Recent conversions", "Rate alerts", "Fees"], rows.Skip(home.Count).Select(r => r.Title));
        Assert.All(rows.Skip(home.Count), r => Assert.Equal(PaletteRowKind.Link, r.Kind));
    }

    [Fact]
    public void Apply_ToolsSubtitles()
    {
        IReadOnlyList<PaletteRow> rows = HomeLinksComposer.Apply(ConversionRowComposer.Home(Context(), 1.0968), Context());

        PaletteRow favorites = rows.Single(r => r.Kind == PaletteRowKind.Info && r.Primary.Kind == PaletteActionKind.OpenFavorites);
        Assert.Equal("Choose and reorder your currencies", favorites.Subtitle);
        Assert.Equal(
            ["Convert the amount you copied", "Your last conversions", "Get notified when a rate moves", "Card and bank fees"],
            rows.Where(r => r.Kind == PaletteRowKind.Link).Select(r => r.Subtitle));
    }

    [Fact]
    public void Apply_OtherHomeRowsSubtitlesUnchanged()
    {
        IReadOnlyList<PaletteRow> home = ConversionRowComposer.Home(Context(), 1.0968);
        IReadOnlyList<PaletteRow> rows = HomeLinksComposer.Apply(home, Context());

        Assert.Equal(
            home.Where(r => r.Primary.Kind != PaletteActionKind.OpenFavorites).Select(r => r.Subtitle),
            rows.Take(home.Count).Where(r => r.Primary.Kind != PaletteActionKind.OpenFavorites).Select(r => r.Subtitle));
    }
}
