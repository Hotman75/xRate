using xRate.Core.History;
using xRate.Presentation.Palette;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette.LotE;

/// <summary>7-day tag on the favorites.</summary>
public class FavoritesTrendComposerTests
{
    private static readonly DateOnly Today = new(2026, 11, 30);

    private static RateSeries Week(Core.Currencies.CurrencyCode @base, Core.Currencies.CurrencyCode quote, double first, double last) =>
        new(@base, quote, [new RatePoint(Today.AddDays(-7), first), new RatePoint(Today, last)], false);

    private static IReadOnlyList<PaletteRow> Rows(string query = "250")
    {
        PaletteContext context = Context();
        return FavoritesRowComposer.Build(PaletteInterpreter.Interpret(query, context, Today), Favorites("USD", "GBP"), context, Rates);
    }

    [Fact]
    public void Apply_AddsWeekTag_OnlyToFavoritesWithSeries()
    {
        var series = new Dictionary<string, RateSeries> { ["USD"] = Week(Eur, Usd, 1.0, 1.0124) };
        IReadOnlyList<PaletteRow> rows = FavoritesTrendComposer.Apply(Rows(), series, Context());

        PaletteRow usd = rows.Single(r => r.Kind == PaletteRowKind.Favorite && r.Icon == Usd);
        PaletteRow gbp = rows.Single(r => r.Kind == PaletteRowKind.Favorite && r.Icon == Gbp);
        Assert.Equal(new PaletteTag("▲ 1.24% 7d", PaletteTagTone.Up), usd.Tags[^1]);
        Assert.Empty(gbp.Tags);
    }

    [Fact]
    public void WeekChangeTag_ArrowCarriesTheDirection_ToneRepeatsIt()
    {
        Assert.Equal(new PaletteTag("▼ 2.00% 7d", PaletteTagTone.Down), FavoritesTrendComposer.WeekChangeTag(Week(Eur, Usd, 1.0, 0.98), Context()));
        Assert.Equal(new PaletteTag("0.00% 7d", PaletteTagTone.Neutral), FavoritesTrendComposer.WeekChangeTag(Week(Eur, Usd, 1.0, 1.0), Context()));
        Assert.Null(FavoritesTrendComposer.WeekChangeTag(null, Context()));
    }

    [Fact]
    public void Apply_SeriesOfAnotherBase_Ignored()
    {
        var series = new Dictionary<string, RateSeries> { ["USD"] = Week(Gbp, Usd, 1.0, 1.1) };
        IReadOnlyList<PaletteRow> before = Rows();
        IReadOnlyList<PaletteRow> after = FavoritesTrendComposer.Apply(before, series, Context());
        Assert.Equal(before.Select(r => r.Tags.Count), after.Select(r => r.Tags.Count));
    }

    [Fact]
    public void WeekTag_Negative_AndTooShort()
    {
        Assert.Equal("-2.00% 7d", FavoritesTrendComposer.WeekTag(Week(Eur, Usd, 1.0, 0.98), Context()));
        Assert.Null(FavoritesTrendComposer.WeekTag(null, Context()));
        Assert.Null(FavoritesTrendComposer.WeekTag(new RateSeries(Eur, Usd, [new RatePoint(Today, 1)], false), Context()));
    }

    [Fact]
    public void Apply_NoSeries_ReturnsSameRows()
    {
        IReadOnlyList<PaletteRow> rows = Rows();
        Assert.Same(rows, FavoritesTrendComposer.Apply(rows, new Dictionary<string, RateSeries>(), Context()));
    }
}
