using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Presentation.Palette;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette;

/// <summary>"Favorites" section of the home view: one row per favorite pair, default source → favorite.</summary>
public class HomeFavoritesComposerTests
{
    private static readonly DateOnly Today = new(2026, 12, 5);
    private static readonly CurrencyCode Cad = CurrencyCode.Parse("CAD");
    private static readonly CurrencyCode Aud = CurrencyCode.Parse("AUD");

    private static RateSeries Week(CurrencyCode @base, CurrencyCode quote, double first, double last) =>
        new(@base, quote, [new RatePoint(Today.AddDays(-7), first), new RatePoint(Today, last)], false);

    private static double? Known(CurrencyCode to) => Rate("EUR", to.Value);

    private static string PairNames(CurrencyCode from, CurrencyCode to) =>
        $"{PaletteCurrencyNames.NameOf(from, null) ?? from.Value} to {PaletteCurrencyNames.NameOf(to, null) ?? to.Value}";

    [Fact]
    public void Targets_SkipsSourceEmptyAndDuplicates_CappedAtFive()
    {
        Assert.Equal(
            [Usd, Gbp, Jpy, Chf, Btc],
            HomeFavoritesComposer.Targets(Eur, [Usd, Eur, default, Gbp, Usd, Jpy, Chf, Btc, Cad, Aud]));
        Assert.Empty(HomeFavoritesComposer.Targets(Eur, [Eur]));
        Assert.Equal(5, HomeFavoritesComposer.MaxRows);
    }

    [Fact]
    public void Rows_KnownRate_RateTitleNamesSubtitleTargetFlagDetails()
    {
        IReadOnlyList<PaletteRow> rows = HomeFavoritesComposer.Rows(Context(), [Usd, Gbp], Known, null, null);

        Assert.Equal(2, rows.Count);
        PaletteRow usd = rows[0];
        Assert.Equal(PaletteRowKind.Rate, usd.Kind);
        Assert.Equal("1 EUR = 1.0968 USD", usd.Title);
        Assert.Equal(PairNames(Eur, Usd), usd.Subtitle);
        Assert.Equal(Usd, usd.Icon);
        Assert.Empty(usd.Tags);
        Assert.True(usd.WithSyncInfo);
        Assert.False(rows[1].WithSyncInfo);

        Assert.NotNull(usd.Details);
        Assert.Equal((Eur, Usd, 1d, 1.0968), (usd.Details!.From, usd.Details.To, usd.Details.Amount, usd.Details.Rate));
        Assert.Null(usd.Details.AsOf);
    }

    [Fact]
    public void Rows_PrimaryAction_SameAsTheFormerHomeRateRow()
    {
        PaletteRow former = ConversionRowComposer.Home(Context(), 1.0968).Single(r => r.Kind == PaletteRowKind.Rate);
        PaletteRow row = HomeFavoritesComposer.Rows(Context(), [Usd], Known, null, null)[0];

        Assert.Equal(former.Primary, row.Primary);
        Assert.Equal(former.Title, row.Title);
        Assert.Equal(Names(former.More), Names(row.More));
    }

    [Fact]
    public void Rows_UnknownRate_Placeholder()
    {
        IReadOnlyList<PaletteRow> rows = HomeFavoritesComposer.Rows(Context(), [Usd], _ => null, null, null);

        PaletteRow row = Assert.Single(rows);
        Assert.Equal(PaletteRowKind.Rate, row.Kind);
        Assert.Equal("1 EUR = ... USD", row.Title);
        Assert.Equal(PairNames(Eur, Usd), row.Subtitle);
        Assert.Equal(Usd, row.Icon);
        Assert.Null(row.Details);
        Assert.Equal(V1Menu(withRefresh: true), Names(row.More));
    }

    [Fact]
    public void Rows_WeekSeries_AddsTrendTag_OnlyForTheSourceBase()
    {
        var series = new Dictionary<string, RateSeries>
        {
            ["USD"] = Week(Eur, Usd, 1.0, 1.0042),
            ["GBP"] = Week(Usd, Gbp, 1.0, 1.1), // another base: ignored
        };
        IReadOnlyList<PaletteRow> rows = HomeFavoritesComposer.Rows(Context(), [Usd, Gbp], Known, series, null);

        Assert.Equal([new PaletteTag("▲ 0.42% 7d", PaletteTagTone.Up)], rows[0].Tags);
        Assert.Empty(rows[1].Tags);
    }

    [Fact]
    public void Rows_French_RateInCulture()
    {
        PaletteRow row = HomeFavoritesComposer.Rows(Context(Fr), [Usd], Known, null, null)[0];
        Assert.Equal("1 EUR = 1,0968 USD", row.Title);
    }

    [Fact]
    public void Apply_ReplacesTheRateRow_KeepsTheOthers()
    {
        IReadOnlyList<PaletteRow> home = ConversionRowComposer.Home(Context(), 1.0968);
        IReadOnlyList<PaletteRow> favorites = HomeFavoritesComposer.Rows(Context(), [Usd, Gbp, Jpy], Known, null, null);

        IReadOnlyList<PaletteRow> rows = HomeFavoritesComposer.Apply(home, favorites);

        Assert.Equal(home.Count - 1 + 3, rows.Count);
        Assert.Equal(home.Where(r => r.Kind != PaletteRowKind.Rate), rows.Where(r => r.Kind != PaletteRowKind.Rate));
        Assert.Equal(favorites, rows.Where(r => r.Kind == PaletteRowKind.Rate));
        Assert.Equal(PaletteRowKind.Hint, rows[0].Kind);
        Assert.Same(favorites[0], rows[1]);
    }

    [Fact]
    public void Apply_UnknownRates_PlaceholdersReplaceTheRateRow()
    {
        IReadOnlyList<PaletteRow> home = ConversionRowComposer.Home(Context(), null);
        IReadOnlyList<PaletteRow> favorites = HomeFavoritesComposer.Rows(
            Context(), [Usd, Gbp], to => to == Usd ? 1.0968 : null, null, null);

        IReadOnlyList<PaletteRow> rows = HomeFavoritesComposer.Apply(home, favorites);

        Assert.Equal(PaletteRowKind.Hint, rows[0].Kind);
        Assert.Equal(["1 EUR = 1.0968 USD", "1 EUR = ... GBP"], rows.Where(r => r.Kind == PaletteRowKind.Rate).Select(r => r.Title));
        Assert.Equal(home.Where(r => r.Kind != PaletteRowKind.Rate), rows.Where(r => r.Kind != PaletteRowKind.Rate));
        Assert.Equal(home.Count - 1 + 2, rows.Count);
        Assert.Null(rows.Single(r => r.Title == "1 EUR = ... GBP").Details);
    }

    [Fact]
    public void Apply_NoFavorites_FallsBackToTheDefaultPairRow()
    {
        IReadOnlyList<PaletteRow> home = ConversionRowComposer.Home(Context(), 1.0968);
        Assert.Same(home, HomeFavoritesComposer.Apply(home, []));
    }
}
