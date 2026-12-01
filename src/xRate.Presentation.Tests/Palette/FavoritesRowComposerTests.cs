using System.Globalization;
using xRate.Presentation.Palette;
using xRate.Presentation.Tests.Fakes;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette;

public class FavoritesRowComposerTests
{
    private static IReadOnlyList<PaletteRow> Build(
        string query, PaletteFavoritesState favorites, CultureInfo? culture = null, PaletteRateLookup? rates = null)
    {
        PaletteContext context = Context(culture);
        return FavoritesRowComposer.Build(PaletteInterpreter.Interpret(query, context), favorites, context, rates ?? Rates);
    }

    [Fact]
    public void Build_EmptyQuery_OneSourceThenFavorites()
    {
        IReadOnlyList<PaletteRow> rows = Build("", Favorites("USD", "GBP"));
        Assert.Equal([PaletteRowKind.Source, PaletteRowKind.Favorite, PaletteRowKind.Favorite], rows.Select(r => r.Kind));

        PaletteRow source = rows[0];
        Assert.Equal("1.00 EUR", source.Title);
        Assert.Equal("Euro · Favorites source currency", source.Subtitle);
        Assert.Equal(Eur, source.Icon);
        Assert.True(source.WithSyncInfo);
        Assert.Equal("Refresh rates", source.More[^1].Name);

        Assert.Equal("1.10 USD", rows[1].Title);
        Assert.Equal("US Dollar · 1 EUR = 1.0968 USD", rows[1].Subtitle);
        Assert.Equal(Usd, rows[1].Icon);
        Assert.Equal("GBP", rows[2].Icon!.Value.Value);
    }

    [Fact]
    public void Build_Amount_Section2Example()
    {
        IReadOnlyList<PaletteRow> rows = Build("250", Favorites("USD"), Fr);
        Assert.Equal("250,00 EUR", rows[0].Title);
        Assert.Equal("274,20 USD", rows[1].Title);
        Assert.Equal("US Dollar · 1 EUR = 1,0968 USD", rows[1].Subtitle);
        Assert.Equal("274,20", rows[1].Primary.Text);
    }

    [Fact]
    public void Build_FavoriteRowActions()
    {
        PaletteRow usd = Build("250", Favorites("USD"))[1];
        Assert.Equal("Copy Result", usd.Primary.Name);
        Assert.Equal("274.20", usd.Primary.Text);
        Assert.Equal(
            ["Copy with code", "Copy raw value", "Open in xRate", "Remove from favorites", .. V1Menu(withRefresh: true)],
            Names(usd.More));
        Assert.Equal("274.20 USD", usd.More[0].Text);
        Assert.Equal((Eur, Usd), (usd.More[2].Base!.Value, usd.More[2].Quote!.Value));
        Assert.Equal(Usd, usd.More[3].Base);
        Assert.False(usd.WithSyncInfo);
    }

    [Fact]
    public void Build_TypedSource_ReplacesSourceForTheView()
    {
        IReadOnlyList<PaletteRow> rows = Build("250 gbp", Favorites("USD", "GBP"));
        Assert.Equal("250.00 GBP", rows[0].Title);
        Assert.Equal("British Pound · Favorites source currency", rows[0].Subtitle);
        PaletteRow usd = Assert.Single(rows, r => r.Kind == PaletteRowKind.Favorite); // GBP is the source of the view
        Assert.Equal($"{(250 * 1.0968 / 0.8541).ToString("N2", En)} USD", usd.Title);
        Assert.Equal($"US Dollar · 1 GBP = {(1.0968 / 0.8541).ToString("N4", En)} USD", usd.Subtitle);
    }

    [Fact]
    public void Build_MixedTerms_TotalInSource()
    {
        IReadOnlyList<PaletteRow> rows = Build("100 usd + 50 eur", Favorites("USD"));
        double total = 100 / 1.0968 + 50;
        Assert.Equal($"{total.ToString("N2", En)} EUR", rows[0].Title);
        Assert.Equal($"{(total * 1.0968).ToString("N2", En)} USD", rows[1].Title);
    }

    [Fact]
    public void Build_MixedTerms_MissingRate_Error()
    {
        PaletteRow row = Assert.Single(Build("100 usd + 50 eur", Favorites("USD"), rates: NoRates));
        Assert.Equal(PaletteRowKind.Error, row.Kind);
        Assert.Equal("No rate available for USD", row.Title);
    }

    [Fact]
    public void Build_TypedTarget_First()
    {
        IReadOnlyList<PaletteRow> rows = Build("100 to jpy", Favorites("USD", "GBP"));
        Assert.Equal(["EUR", "JPY", "USD", "GBP"], rows.Select(r => r.Icon!.Value.Value));
        Assert.Equal("16,520.00 JPY", rows[1].Title);
        Assert.Equal(PaletteActionKind.AddFavorite, rows[1].More.Single(a => a.Kind is PaletteActionKind.AddFavorite).Kind);
    }

    [Fact]
    public void Build_TypedTargetAlreadyFavorite_MovedFirstOnce()
    {
        IReadOnlyList<PaletteRow> rows = Build("100 to gbp", Favorites("USD", "GBP"));
        Assert.Equal(["EUR", "GBP", "USD"], rows.Select(r => r.Icon!.Value.Value));
    }

    [Fact]
    public void Build_NoFavorite_EmptyHint()
    {
        IReadOnlyList<PaletteRow> rows = Build("", Favorites());
        Assert.Equal([PaletteRowKind.Source, PaletteRowKind.Info], rows.Select(r => r.Kind));
        Assert.Equal("No favorites yet", rows[1].Title);
    }

    [Fact]
    public void Build_OneFavorite()
    {
        IReadOnlyList<PaletteRow> rows = Build("", Favorites("CHF"));
        Assert.Equal(2, rows.Count);
        Assert.Equal("Swiss Franc", rows[1].Subtitle.Split(" · ")[0]);
    }

    [Fact]
    public void Build_TwelveFavorites_AllShownInOrder()
    {
        string[] codes = ["USD", "GBP", "JPY", "CHF", "TRY", "BTC", "XAU", "USDT", "CAD", "AUD", "SEK", "NOK"];
        IReadOnlyList<PaletteRow> rows = Build("", Favorites(codes));
        Assert.Equal(13, rows.Count);
        Assert.Equal(codes, rows.Skip(1).Select(r => r.Icon!.Value.Value));
    }

    [Fact]
    public void Build_RateMissingForOneFavorite_Placeholder()
    {
        PaletteRow cad = Build("", Favorites("CAD"))[1];
        Assert.Equal("— CAD", cad.Title);
        Assert.Equal("Canadian Dollar · No rate available for CAD", cad.Subtitle);
        Assert.Equal(PaletteActionKind.None, cad.Primary.Kind);
        Assert.DoesNotContain(cad.More, a => a.Kind == PaletteActionKind.CopyText);
    }

    [Fact]
    public void Build_Unavailable_InMemoryRowsThenOpenAppHint()
    {
        IReadOnlyList<PaletteRow> rows = Build("", Unavailable("USD"));
        Assert.Equal([PaletteRowKind.Source, PaletteRowKind.Favorite, PaletteRowKind.Info], rows.Select(r => r.Kind));
        Assert.Equal("Open xRate to manage favorites", rows[^1].Title);
        Assert.Equal(PaletteActionKind.LaunchApp, rows[^1].Primary.Kind);
        Assert.DoesNotContain(rows, r => r.More.Any(a => a.Kind is PaletteActionKind.AddFavorite or PaletteActionKind.RemoveFavorite));
    }

    [Fact]
    public void Build_UnavailableWithoutFavorite_NoEmptyHint()
    {
        IReadOnlyList<PaletteRow> rows = Build("", Unavailable());
        Assert.Equal(["1.00 EUR", "Open xRate to manage favorites"], rows.Select(r => r.Title));
    }

    [Fact]
    public void Build_ErrorQuery_ErrorRow() =>
        Assert.Equal("Can't divide by zero", Assert.Single(Build("10/0", Favorites("USD"))).Title);

    [Fact]
    public void Build_Catalog_NamesFromCatalog()
    {
        PaletteContext context = Context();
        IReadOnlyList<PaletteRow> rows = FavoritesRowComposer.Build(
            PaletteInterpreter.Interpret("", context), Favorites("USD"), context, Rates, new FakeCurrencyCatalog());
        Assert.Equal("US dollar · 1 EUR = 1.0968 USD", rows[1].Subtitle);
    }
}
