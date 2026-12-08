using xRate.Core.Charting;
using xRate.Core.History;
using xRate.Core.Models;
using xRate.Presentation.Imaging;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Details;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;
using static xRate.Presentation.Tests.Palette.Results.ResultFixtures;

namespace xRate.Presentation.Tests.Palette.Details;

public sealed class PairHeroCaptionComposerTests
{
    private static readonly PaletteDetailsSeed Seed = new(Eur, Usd, 250, 1.0834);

    private static HeroCaption? Compose(PaletteDetailsSeed seed, RateSeries? series = null) =>
        PairHeroCaptionComposer.Compose(seed, new PaletteDetailsData(null, series, NowUtc, Today), Context());

    private static RateSeries Series(params double[] rates) =>
        new(Eur, Usd, rates.Select((r, i) => new RatePoint(Today.AddDays(i - rates.Length), r)).ToList(), false);

    [Fact]
    public void Compose_WithSeries_PeriodRateAndWeekBadge()
    {
        RateSeries series = Series(1.00, 1.01, 1.02, 1.03, 1.04, 1.05, 1.06, 1.07, 1.08);

        HeroCaption caption = Assert.IsType<HeroCaption>(Compose(Seed, series));

        Assert.Equal("EUR → USD · 30 days", caption.Label);
        Assert.Equal("1.0834", caption.Value);
        PaletteTag tag = FavoritesTrendComposer.WeekChangeTag(series, Context())!;
        Assert.Equal(tag.Text, caption.Badge);
        Assert.EndsWith("% 7d", caption.Badge, StringComparison.Ordinal);
        Assert.Equal(TrendDirection.Up, caption.BadgeDirection);
    }

    [Fact]
    public void Compose_FallingSeries_DownBadge()
    {
        HeroCaption caption = Compose(Seed, Series(1.08, 1.07, 1.06, 1.05, 1.04, 1.03, 1.02, 1.01, 1.00))!;

        Assert.Equal(TrendDirection.Down, caption.BadgeDirection);
        Assert.StartsWith("▼ ", caption.Badge, StringComparison.Ordinal);
    }

    [Fact]
    public void Compose_NoSeries_PairOnlyNoBadge()
    {
        HeroCaption caption = Compose(Seed)!;

        Assert.Equal("EUR → USD", caption.Label);
        Assert.Equal("1.0834", caption.Value);
        Assert.Null(caption.Badge);
    }

    [Fact]
    public void Compose_SeriesOfAnotherPair_Ignored()
    {
        var other = new RateSeries(Usd, Eur, [new RatePoint(Today.AddDays(-2), 0.9), new RatePoint(Today.AddDays(-1), 0.91)], false);

        Assert.Equal(new HeroCaption("EUR → USD", "1.0834"), Compose(Seed, other));
    }

    [Fact]
    public void Compose_DatedRate_NoPeriodNoBadge()
    {
        HeroCaption caption = Compose(Seed with { AsOf = new DateOnly(2024, 3, 1) }, Series(1.00, 1.05, 1.10))!;

        Assert.Equal("EUR → USD", caption.Label);
        Assert.Null(caption.Badge);
    }

    [Fact]
    public void Compose_Fee_ShowsTheMarketRate()
    {
        Assert.Equal("1.1000", Compose(Seed with { Rate = 1.08, MarketRate = 1.10, FeePercent = 2 })!.Value);
    }

    [Fact]
    public void Compose_SameCurrency_Null() => Assert.Null(Compose(new PaletteDetailsSeed(Eur, Eur, 1, 1)));

    [Fact]
    public void Compose_InvalidRate_Null() => Assert.Null(Compose(Seed with { Rate = double.NaN }));

    [Fact]
    public void Compose_SameInputs_EqualCaptions() => Assert.Equal(Compose(Seed, Series(1.0, 1.1)), Compose(Seed, Series(1.0, 1.1)));
}
