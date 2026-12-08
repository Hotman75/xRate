using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Presentation.Palette;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;
using static xRate.Presentation.Tests.Palette.Results.ResultFixtures;

namespace xRate.Presentation.Tests.Palette.Results;

/// <summary>7-day tag on the result rows of the main page.</summary>
public class ResultTrendComposerTests
{
    private static readonly PaletteFavoritesState NoFavorites = new(false, default, [], 0);

    private static RateSeries Week(CurrencyCode @base, CurrencyCode quote, double first, double last) =>
        new(@base, quote, [new RatePoint(Today.AddDays(-7), first), new RatePoint(Today, last)], false);

    private static IReadOnlyList<PaletteRow> Rows(string text)
    {
        PaletteIntent intent = Interpret(text);
        return PaletteResultComposer.Compose(intent, Context(), Live(intent), null, NoFavorites, withPairActions: true).Rows;
    }

    [Fact]
    public void SinglePair_RequestAndTag()
    {
        IReadOnlyList<PaletteRow> rows = Rows("100 eur to usd");

        (CurrencyCode source, IReadOnlyList<CurrencyCode> quotes) = ResultTrendComposer.SeriesRequest(rows, Context())!.Value;
        Assert.Equal(Eur, source);
        Assert.Equal([Usd], quotes);

        var series = new Dictionary<string, RateSeries> { ["USD"] = Week(Eur, Usd, 1.0, 1.0042) };
        IReadOnlyList<PaletteRow> tagged = ResultTrendComposer.Apply(rows, series, Context());
        Assert.Equal(new PaletteTag("▲ 0.42% 7d", PaletteTagTone.Up), tagged[0].Tags[^1]);
        Assert.Equal(rows[0].Tags.Count + 1, tagged[0].Tags.Count);
    }

    [Fact]
    public void SeveralTargets_EachRowGetsItsTag()
    {
        IReadOnlyList<PaletteRow> rows = Rows("250 eur to usd, gbp, jpy");

        (CurrencyCode source, IReadOnlyList<CurrencyCode> quotes) = ResultTrendComposer.SeriesRequest(rows, Context())!.Value;
        Assert.Equal(Eur, source);
        Assert.Equal([Usd, Gbp, Jpy], quotes);

        var series = new Dictionary<string, RateSeries>
        {
            ["USD"] = Week(Eur, Usd, 1.0, 1.01),
            ["GBP"] = Week(Eur, Gbp, 1.0, 0.98),
        };
        IReadOnlyList<PaletteRow> tagged = ResultTrendComposer.Apply(rows, series, Context());
        PaletteRow usd = tagged.Single(r => r.Details?.To == Usd);
        PaletteRow gbp = tagged.Single(r => r.Details?.To == Gbp);
        PaletteRow jpy = tagged.Single(r => r.Details?.To == Jpy);
        Assert.Equal(PaletteTagTone.Up, usd.Tags[^1].Tone);
        Assert.Equal(new PaletteTag("▼ 2.00% 7d", PaletteTagTone.Down), gbp.Tags[^1]);
        Assert.Equal(rows.Single(r => r.Details?.To == Jpy).Tags, jpy.Tags);
    }

    [Fact]
    public void DatedRows_NotEligible()
    {
        IReadOnlyList<PaletteRow> rows = Rows("100 eur to usd");
        IReadOnlyList<PaletteRow> dated = [.. rows.Select(r => r.Details is null ? r : r with { Details = r.Details with { AsOf = new DateOnly(2024, 3, 1) } })];

        Assert.Null(ResultTrendComposer.SeriesRequest(dated, Context()));
        var series = new Dictionary<string, RateSeries> { ["USD"] = Week(Eur, Usd, 1.0, 1.01) };
        Assert.Equal(dated.Select(r => r.Tags.Count), ResultTrendComposer.Apply(dated, series, Context()).Select(r => r.Tags.Count));
    }

    [Fact]
    public void OtherReadingAndSameCurrency_NotEligible()
    {
        IReadOnlyList<PaletteRow> rows = Rows("100 eur to usd");
        IReadOnlyList<PaletteRow> other = [.. rows.Select(r => r with { Section = "Other reading" })];
        Assert.Null(ResultTrendComposer.SeriesRequest(other, Context()));

        Assert.Null(ResultTrendComposer.SeriesRequest(Rows("100 usd"), Context()));
    }

    [Fact]
    public void SeriesOfAnotherBase_Ignored_EmptySeries_SameRows()
    {
        IReadOnlyList<PaletteRow> rows = Rows("100 eur to usd");
        var series = new Dictionary<string, RateSeries> { ["USD"] = Week(Gbp, Usd, 1.0, 1.1) };
        Assert.Equal(rows.Select(r => r.Tags.Count), ResultTrendComposer.Apply(rows, series, Context()).Select(r => r.Tags.Count));
        Assert.Same(rows, ResultTrendComposer.Apply(rows, new Dictionary<string, RateSeries>(), Context()));
    }
}
