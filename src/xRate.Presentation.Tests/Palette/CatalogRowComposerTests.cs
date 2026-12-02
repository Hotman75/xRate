using xRate.Core.Currencies;
using xRate.Presentation.Palette;
using xRate.Presentation.Tests.Fakes;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette;

public class CatalogRowComposerTests
{
    private static readonly CurrencyInfo[] Catalog =
    [
        StubCurrencyCatalog.Info("BTC", "Bitcoin", CurrencyKind.Crypto, "₿"),
        StubCurrencyCatalog.Info("EUR", "Euro", CurrencyKind.Fiat, "€"),
        StubCurrencyCatalog.Info("XAU", "Gold", CurrencyKind.Metal),
        StubCurrencyCatalog.Info("USD", "US Dollar", CurrencyKind.Fiat, "$"),
        StubCurrencyCatalog.Info("ETH", "Ethereum", CurrencyKind.Crypto, "Ξ"),
    ];

    private static IReadOnlyList<PaletteRow> Build(PaletteFavoritesState? favorites = null) =>
        CatalogRowComposer.Build(Catalog, favorites ?? Favorites("USD"), Context());

    [Fact]
    public void Build_HeaderKept()
    {
        PaletteRow header = Build()[0];
        Assert.Equal(PaletteRowKind.Header, header.Kind);
        Assert.Equal("Code", header.Title);
        Assert.Equal("Name · Symbol", header.Subtitle);
        Assert.Null(header.Section);
        Assert.Equal(PaletteActionKind.None, header.Primary.Kind);
    }

    [Fact]
    public void Build_SectionsFiatMetalsCrypto_InputOrderKept()
    {
        IReadOnlyList<PaletteRow> rows = Build();
        Assert.Equal(["EUR", "USD", "XAU", "BTC", "ETH"], rows.Skip(1).Select(r => r.Title));
        Assert.Equal(["Fiat", "Fiat", "Metals", "Crypto", "Crypto"], rows.Skip(1).Select(r => r.Section));
        Assert.All(rows.Skip(1), r => Assert.Equal(PaletteRowKind.Currency, r.Kind));
    }

    [Fact]
    public void Build_EmptySection_Skipped()
    {
        IReadOnlyList<PaletteRow> rows = CatalogRowComposer.Build([Catalog[1]], Favorites(), Context());
        Assert.Equal(2, rows.Count);
    }

    [Fact]
    public void Build_LocalizedName_KeepsEnglishNameSearchable()
    {
        CurrencyInfo usd = StubCurrencyCatalog.Info("USD", "Dollar des États-Unis", CurrencyKind.Fiat, "$") with { EnglishName = "US Dollar" };
        CurrencyInfo xau = StubCurrencyCatalog.Info("XAU", "Or", CurrencyKind.Metal) with { EnglishName = "Gold" };
        IReadOnlyList<PaletteRow> rows = CatalogRowComposer.Build([usd, xau], Favorites(), Context());
        Assert.Equal("Dollar des États-Unis (US Dollar) · $", rows.Single(r => r.Title == "USD").Subtitle);
        Assert.Equal("Or (Gold)", rows.Single(r => r.Title == "XAU").Subtitle);
    }

    [Fact]
    public void Build_V1Subtitle()
    {
        IReadOnlyList<PaletteRow> rows = Build();
        Assert.Equal("Euro · €", rows.Single(r => r.Title == "EUR").Subtitle);
        Assert.Equal("Gold", rows.Single(r => r.Title == "XAU").Subtitle);
    }

    [Fact]
    public void Build_CopyIsoCodePrimary_ThenActions()
    {
        PaletteRow eth = Build().Single(r => r.Title == "ETH");
        Assert.Equal("Copy ISO Code", eth.Primary.Name);
        Assert.Equal("ETH", eth.Primary.Text);
        Assert.Equal(CurrencyCode.Parse("ETH"), eth.Icon);
        Assert.Equal(["Copy name", "Add to favorites", "Open in xRate"], Names(eth.More));
        Assert.Equal("Ethereum", eth.More[0].Text);
        Assert.Equal((Eur, CurrencyCode.Parse("ETH")), (eth.More[2].Base!.Value, eth.More[2].Quote!.Value));
    }

    [Fact]
    public void Build_FavoriteAndSourceTags()
    {
        IReadOnlyList<PaletteRow> rows = Build(Favorites("USD", "BTC"));
        Assert.Equal(["Favorite"], rows.Single(r => r.Title == "USD").Tags);
        Assert.Equal(["Source"], rows.Single(r => r.Title == "EUR").Tags);
        Assert.Empty(rows.Single(r => r.Title == "XAU").Tags);
        Assert.Contains(rows.Single(r => r.Title == "BTC").More, a => a.Kind == PaletteActionKind.RemoveFavorite);
    }

    [Fact]
    public void Build_SourceRow_NoToggleNoOpen()
    {
        PaletteRow eur = Build().Single(r => r.Title == "EUR");
        Assert.Equal(["Copy name"], Names(eur.More));
    }

    [Fact]
    public void Build_FavoritesUnavailable_TagsButNoToggle()
    {
        IReadOnlyList<PaletteRow> rows = Build(Unavailable("USD"));
        PaletteRow usd = rows.Single(r => r.Title == "USD");
        Assert.Equal(["Favorite"], usd.Tags);
        Assert.Equal(["Copy name", "Open in xRate"], Names(usd.More));
    }
}
