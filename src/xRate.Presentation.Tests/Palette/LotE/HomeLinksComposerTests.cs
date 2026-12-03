using xRate.Presentation.Palette;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette.LotE;

/// <summary>Lot E : liens de l'accueil après les lignes v1 inchangées.</summary>
public class HomeLinksComposerTests
{
    [Fact]
    public void Apply_HomeKept_LinksAppended()
    {
        IReadOnlyList<PaletteRow> home = ConversionRowComposer.Home(Context(), 1.0968);
        IReadOnlyList<PaletteRow> rows = HomeLinksComposer.Apply(home, Context());

        Assert.Equal(home, rows.Take(home.Count));
        Assert.Equal(
            [PaletteActionKind.OpenClipboard, PaletteActionKind.OpenRecentConversions, PaletteActionKind.OpenAlerts, PaletteActionKind.OpenFees],
            rows.Skip(home.Count).Select(r => r.Primary.Kind));
        Assert.Equal(["Convert clipboard", "Recent conversions", "Rate alerts", "Fees"], rows.Skip(home.Count).Select(r => r.Title));
        Assert.All(rows.Skip(home.Count), r => Assert.Equal(PaletteRowKind.Link, r.Kind));
    }
}
