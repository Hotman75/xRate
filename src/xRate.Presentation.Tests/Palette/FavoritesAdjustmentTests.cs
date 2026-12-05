using xRate.Core.Currencies;
using xRate.Core.Rates.Adjustments;
using xRate.Presentation.Palette;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette;

/// <summary>Fees and custom rates on the Favorites page, identical to the main page.</summary>
public class FavoritesAdjustmentTests
{
    private static readonly DateOnly Today = new(2026, 11, 30);
    private static readonly RateAdjustment Fee = new(2.5, []);
    private static readonly RateAdjustment NegativeFee = new(-1.5, []);
    private static readonly RateAdjustment Custom = new(2.5, [new CustomRate(Usd, Eur, 0.9)]);

    private static IReadOnlyList<PaletteRow> Favorites(string query, RateAdjustment? adjustment, PaletteRateLookup? rates = null)
    {
        PaletteContext context = Context();
        PaletteIntent intent = PaletteInterpreter.Interpret(query, context, Today);
        return FavoritesAdjustment.Build(
            intent, PaletteFixtures.Favorites("USD", "GBP", "JPY"), context, rates ?? Rates, adjustment, catalog: null);
    }

    /// <summary>What the main page shows for <paramref name="query"/> (same string as AdjustedResult of the extension).</summary>
    private static PaletteRow MainPage(string query, RateAdjustment adjustment, CurrencyCode from, CurrencyCode to)
    {
        PaletteContext context = Context();
        PaletteIntent intent = PaletteInterpreter.Interpret(query, context, Today);
        RateAdjustment today = adjustment.ForDate(null);
        PaletteComputation computation = PaletteCalculator.Compute(intent, context, PaletteAdjustments.Decorate(Rates, today));
        IReadOnlyList<string> tags = PaletteAdjustments.Tags([new(from, to)], today, null, null, context);
        return ConversionRowComposer.Result(intent, computation, context, PaletteFixtures.Favorites("USD"), tags)[0];
    }

    private static PaletteRow Row(IReadOnlyList<PaletteRow> rows, CurrencyCode code) =>
        rows.Single(r => r.Kind == PaletteRowKind.Favorite && r.Icon == code);

    public static TheoryData<string, string, string> SameAsMainPage => new()
    {
        { "250", "250 eur to usd", "USD" },
        { "250", "250 eur to gbp", "GBP" },
        { "250", "250 eur to jpy", "JPY" },
        { "250 gbp", "250 gbp to usd", "USD" },
        { "1", "1 eur to usd", "USD" },
    };

    [Theory]
    [MemberData(nameof(SameAsMainPage))]
    public void Fee_SameAmountAndTagsAsMainPage(string favoritesQuery, string mainQuery, string code)
    {
        CurrencyCode target = CurrencyCode.Parse(code);
        PaletteRow favorite = Row(Favorites(favoritesQuery, Fee), target);
        PaletteRow main = MainPage(mainQuery, Fee, SourceOf(favoritesQuery), target);

        Assert.Equal(main.Title, favorite.Title);
        Assert.Equal(main.Primary.Text, favorite.Primary.Text);
        Assert.Equal(main.Tags, favorite.Tags);
        Assert.Equal(["incl. 2.5% fee"], favorite.Tags);
    }

    [Fact]
    public void NegativeFee_SameAmountAsMainPage()
    {
        PaletteRow favorite = Row(Favorites("100", NegativeFee), Usd);
        PaletteRow main = MainPage("100 eur to usd", NegativeFee, Eur, Usd);

        Assert.Equal(main.Title, favorite.Title);
        Assert.Equal(main.Tags, favorite.Tags);
    }

    [Fact]
    public void CustomRate_UsedBothWays_WithoutFee_SameAsMainPage()
    {
        IReadOnlyList<PaletteRow> rows = Favorites("100", Custom);

        PaletteRow usd = Row(rows, Usd);
        PaletteRow main = MainPage("100 eur to usd", Custom, Eur, Usd);
        Assert.Equal(main.Title, usd.Title);
        Assert.Equal(main.Primary.Text, usd.Primary.Text);
        Assert.Equal(["custom rate"], usd.Tags);
        Assert.Equal((100 / 0.9).ToString("0.00", En), usd.Primary.Text);

        // Other pairs keep the fee.
        PaletteRow gbp = Row(rows, Gbp);
        Assert.Equal(MainPage("100 eur to gbp", Custom, Eur, Gbp).Title, gbp.Title);
        Assert.Equal(["incl. 2.5% fee"], gbp.Tags);
    }

    [Fact]
    public void MultiTerm_FeeTakenOnce_SameTotalAsMainPage()
    {
        PaletteRow favorite = Row(Favorites("100 usd + 50 gbp", Fee), Jpy);
        PaletteRow main = MainPage("100 usd + 50 gbp to jpy", Fee, Eur, Jpy);

        Assert.Equal(main.Title, favorite.Title);
    }

    [Fact]
    public void SourceRow_NotAdjusted()
    {
        PaletteRow plain = Favorites("250", null)[0], adjusted = Favorites("250", Fee)[0];

        Assert.Equal(PaletteRowKind.Source, adjusted.Kind);
        Assert.Equal((plain.Title, plain.Subtitle, plain.Primary.Text), (adjusted.Title, adjusted.Subtitle, adjusted.Primary.Text));
        Assert.Empty(adjusted.Tags);
    }

    [Fact]
    public void NoAdjustment_SameRowsAsComposer()
    {
        PaletteContext context = Context();
        PaletteIntent intent = PaletteInterpreter.Interpret("250", context, Today);
        var expected = FavoritesRowComposer.Build(intent, PaletteFixtures.Favorites("USD", "GBP", "JPY"), context, Rates, catalog: null);

        Assert.Equal(Titles(expected), Titles(Favorites("250", null)));
        Assert.Equal(Titles(expected), Titles(Favorites("250", RateAdjustment.None)));
        Assert.All(Favorites("250", RateAdjustment.None), r => Assert.Empty(r.Tags));
    }

    [Fact]
    public void MissingRate_NoTag()
    {
        PaletteRateLookup withoutJpy = (from, to) => from == "JPY" || to == "JPY" ? null : Rate(from, to);

        PaletteRow jpy = Row(Favorites("250", Fee, withoutJpy), Jpy);

        Assert.Equal(PaletteActionKind.None, jpy.Primary.Kind);
        Assert.Empty(jpy.Tags);
    }

    [Fact]
    public void DatedQuery_StillRefused()
    {
        PaletteRow row = Assert.Single(Favorites("100 on 2024-03-01", Fee));
        Assert.Equal("Past dates aren't supported here", row.Title);
    }

    [Fact]
    public void Fee_DetailsSeedCarriesMarketRateAndFee()
    {
        PaletteRow row = Row(Favorites("100", Fee), Usd);

        Assert.NotNull(row.Details);
        Assert.Equal(2.5, row.Details.FeePercent);
        Assert.Equal(PaletteCalculator.RateOf(Eur, Usd, Rates), row.Details.MarketRate);
        Assert.Equal(row.Details.MarketRate!.Value * 0.975, row.Details.Rate, 10);
    }

    [Fact]
    public void CustomRate_DetailsSeedHasNoFee()
    {
        PaletteRow row = Row(Favorites("100 usd to eur", Custom), Eur);

        Assert.NotNull(row.Details);
        Assert.Null(row.Details.FeePercent);
        Assert.Null(row.Details.MarketRate);
        Assert.Equal(0.9, row.Details.Rate, 10);
    }

    [Fact]
    public void NoAdjustment_DetailsSeedHasNoFee()
    {
        PaletteRow row = Row(Favorites("100", null), Usd);

        Assert.NotNull(row.Details);
        Assert.Null(row.Details.FeePercent);
    }

    private static CurrencyCode SourceOf(string favoritesQuery) =>
        favoritesQuery.EndsWith("gbp", StringComparison.Ordinal) ? Gbp : Eur;

    private static string[] Titles(IReadOnlyList<PaletteRow> rows) => rows.Select(r => r.Title).ToArray();
}
