using xRate.Presentation.Palette;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette;

/// <summary>Empty states of the extension pages: sentence, hint, one action (former titles kept).</summary>
public class PaletteEmptyStatesTests
{
    private static readonly IPaletteTexts Texts = Context().Texts;

    [Fact]
    public void Favorites_OpensTheCatalog_V1MenuKept()
    {
        PaletteRow row = PaletteEmptyStates.Favorites(Texts);
        Assert.Equal((PaletteRowKind.Info, "No favorites yet"), (row.Kind, row.Title));
        Assert.Equal("Add currencies from the catalog or from any result", row.Subtitle);
        Assert.Equal(PaletteActionKind.OpenCatalog, row.Primary.Kind);
        Assert.Equal(PaletteActions.V1Menu(Texts, false).Select(a => a.Kind), row.More.Select(a => a.Kind));
    }

    [Fact]
    public void Alerts_LaunchesTheAppToCreateOne()
    {
        PaletteRow row = PaletteEmptyStates.Alerts(Texts);
        Assert.Equal("No alerts yet", row.Title);
        Assert.Equal("Get notified when a rate crosses a threshold", row.Subtitle);
        Assert.Equal((PaletteActionKind.LaunchApp, "Create an alert in xRate"), (row.Primary.Kind, row.Primary.Name));
    }

    [Fact]
    public void Conversions_OpensTheMainPage()
    {
        PaletteRow row = PaletteEmptyStates.Conversions(Texts);
        Assert.Equal("No conversions yet", row.Title);
        Assert.Equal((PaletteActionKind.OpenMain, "Convert an amount"), (row.Primary.Kind, row.Primary.Name));
    }

    [Fact]
    public void History_RefreshesTheRates()
    {
        PaletteRow row = PaletteEmptyStates.History(Texts);
        Assert.Equal("History unavailable", row.Title);
        Assert.Equal("Check your connection, then refresh the rates", row.Subtitle);
        Assert.Equal(PaletteActionKind.RefreshRates, row.Primary.Kind);
    }

    [Fact]
    public void Composers_UseTheEmptyStates()
    {
        Assert.Equal(PaletteEmptyStates.Alerts(Texts), AlertsRowComposer.Build([], Context(), Rates)[0], RowComparer.Instance);
        Assert.Equal(PaletteEmptyStates.Conversions(Texts), RecentConversionsRowComposer.Build([], Context(), at => at.UtcDateTime)[0], RowComparer.Instance);
    }

    private sealed class RowComparer : IEqualityComparer<PaletteRow>
    {
        public static readonly RowComparer Instance = new();

        public bool Equals(PaletteRow? x, PaletteRow? y) =>
            x is not null && y is not null && x.Kind == y.Kind && x.Title == y.Title && x.Subtitle == y.Subtitle && x.Primary == y.Primary;

        public int GetHashCode(PaletteRow obj) => obj.Title.GetHashCode(StringComparison.Ordinal);
    }
}
