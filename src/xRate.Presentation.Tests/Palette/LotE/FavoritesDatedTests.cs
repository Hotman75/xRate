using xRate.Core.History;
using xRate.Core.Rates.Adjustments;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Search;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette.LotE;

/// <summary>Lot E (E5) : dates passées sur la page Favorites, sur des taux datés uniquement.</summary>
public class FavoritesDatedTests
{
    private static readonly DateOnly Today = new(2026, 11, 30);
    private static readonly DateOnly AsOf = new(2024, 3, 1);

    private static PaletteIntent Intent(string query) => PaletteInterpreter.Interpret(query, Context(), Today);

    private static PaletteRateSet Dated(params (PaletteRatePair Pair, double Rate, DateOnly Effective)[] rates)
    {
        var dated = rates.ToDictionary(r => r.Pair, r => new HistoricalRate(AsOf, r.Effective, r.Rate));
        return new PaletteRateSet(rates.Select(r => r.Pair).ToList(), AsOf, dated);
    }

    [Fact]
    public void AsOfOf_DatedAndUndated()
    {
        Assert.Equal(AsOf, FavoritesDated.AsOfOf(Intent("250 on 2024-03-01")));
        Assert.Null(FavoritesDated.AsOfOf(Intent("250")));
    }

    [Fact]
    public void Pairs_SourceToEachFavorite()
    {
        IReadOnlyList<PaletteRatePair> pairs = FavoritesDated.Pairs(Intent("250 on 2024-03-01"), Favorites("USD", "GBP", "EUR"));
        Assert.Equal([new PaletteRatePair(Eur, Usd), new PaletteRatePair(Eur, Gbp)], pairs);
    }

    [Fact]
    public void Pairs_SingleCurrency_IsTheSource()
    {
        IReadOnlyList<PaletteRatePair> pairs = FavoritesDated.Pairs(Intent("250 gbp on 2024-03-01"), Favorites("USD"));
        Assert.Equal([new PaletteRatePair(Gbp, Usd)], pairs);
    }

    [Fact]
    public void Pending_LoadingRow()
    {
        PaletteRow row = Assert.Single(FavoritesDated.Pending(AsOf, Context()));
        Assert.Equal("Loading rates…", row.Title);
        Assert.Contains("Mar 1, 2024", row.Subtitle, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildDated_UsesDatedRates_AndTagsDate()
    {
        PaletteRateSet dated = Dated((new PaletteRatePair(Eur, Usd), 1.08, AsOf), (new PaletteRatePair(Eur, Gbp), 0.85, AsOf.AddDays(-1)));
        IReadOnlyList<PaletteRow> rows = FavoritesAdjustment.BuildDated(
            Intent("100 on 2024-03-01"), Favorites("USD", "GBP"), Context(), dated, adjustment: null, catalog: null);

        PaletteRow usd = rows.Single(r => r.Kind == PaletteRowKind.Favorite && r.Icon == Usd);
        PaletteRow gbp = rows.Single(r => r.Kind == PaletteRowKind.Favorite && r.Icon == Gbp);
        Assert.Equal("108.00", usd.Primary.Text);
        Assert.Equal(["rate of Mar 1, 2024"], usd.Tags);
        Assert.Equal(["rate of Feb 29, 2024"], gbp.Tags);
        Assert.DoesNotContain(rows, r => r.Kind == PaletteRowKind.Error);
    }

    [Fact]
    public void BuildDated_FeeKept_CustomRateIgnored()
    {
        PaletteRateSet dated = Dated((new PaletteRatePair(Eur, Usd), 1.0, AsOf));
        var adjustment = new RateAdjustment(2.5, [new CustomRate(Eur, Usd, 2.0)]);
        PaletteRow usd = FavoritesAdjustment.BuildDated(
                Intent("100 on 2024-03-01"), Favorites("USD"), Context(), dated, adjustment, catalog: null)
            .Single(r => r.Kind == PaletteRowKind.Favorite);

        Assert.Equal("97.50", usd.Primary.Text);
        Assert.Equal(["incl. 2.5% fee", "rate of Mar 1, 2024"], usd.Tags);
    }

    [Fact]
    public void PublicBuild_StillRefusesDatedQueries()
    {
        PaletteContext context = Context();
        PaletteRow row = Assert.Single(FavoritesRowComposer.Build(Intent("250 on 2024-03-01"), Favorites("USD"), context, Rates));
        Assert.Equal(PaletteRowKind.Error, row.Kind);
    }
}
