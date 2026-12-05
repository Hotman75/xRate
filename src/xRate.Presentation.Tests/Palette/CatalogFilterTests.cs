using xRate.Core.Currencies;
using xRate.Presentation.Palette;
using xRate.Presentation.Tests.Fakes;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette;

/// <summary>All / Fiat / Crypto / Metals / Favorites filters of the currency catalog page.</summary>
public class CatalogFilterTests
{
    private static readonly CurrencyInfo[] Catalog =
    [
        StubCurrencyCatalog.Info("BTC", "Bitcoin", CurrencyKind.Crypto, "₿"),
        StubCurrencyCatalog.Info("EUR", "Euro", CurrencyKind.Fiat, "€"),
        StubCurrencyCatalog.Info("XAU", "Gold", CurrencyKind.Metal),
        StubCurrencyCatalog.Info("USD", "US Dollar", CurrencyKind.Fiat, "$"),
        StubCurrencyCatalog.Info("ETH", "Ethereum", CurrencyKind.Crypto, "Ξ"),
    ];

    private static string[] Codes(string? id, params string[] favorites) =>
        CatalogFilter.Apply(Catalog, id, Favorites(favorites)).Select(c => c.Code.Value).ToArray();

    [Fact]
    public void Options_OrderAndNames()
    {
        IReadOnlyList<CatalogFilterOption> options = CatalogFilter.Options(Context().Texts);
        Assert.Equal(["all", "fiat", "crypto", "metals", "favorites"], options.Select(o => o.Id));
        Assert.Equal(["All", "Fiat", "Crypto", "Metals", "Favorites"], options.Select(o => o.Name));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("all")]
    [InlineData("unknown")]
    public void Apply_All_KeepsTheCatalog(string? id) =>
        Assert.Same(Catalog, CatalogFilter.Apply(Catalog, id, Favorites("USD")));

    [Fact]
    public void Apply_Kinds_OrderKept()
    {
        Assert.Equal(["EUR", "USD"], Codes(CatalogFilter.FiatId));
        Assert.Equal(["BTC", "ETH"], Codes(CatalogFilter.CryptoId));
        Assert.Equal(["XAU"], Codes(CatalogFilter.MetalsId));
    }

    [Fact]
    public void Apply_Favorites_CatalogOrder()
    {
        Assert.Equal(["BTC", "USD"], Codes(CatalogFilter.FavoritesId, "USD", "BTC"));
        Assert.Empty(Codes(CatalogFilter.FavoritesId));
    }

    [Fact]
    public void Apply_ThenCompose_HeaderTakesTheFirstSection()
    {
        IReadOnlyList<CurrencyInfo> crypto = CatalogFilter.Apply(Catalog, CatalogFilter.CryptoId, Favorites());
        IReadOnlyList<PaletteRow> rows = CatalogRowComposer.Build(crypto, Favorites(), Context());
        Assert.Equal("Crypto", rows[0].Section);
        Assert.Equal(["BTC", "ETH"], rows.Skip(1).Select(r => r.Title));
    }
}
