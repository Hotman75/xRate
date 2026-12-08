using xRate.Core.History;
using xRate.Presentation.Palette.Details;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette.Details;

public class PairHeroStampTests
{
    private static readonly DateOnly Day = new(2026, 11, 30);

    private static RateSeries Series(params RatePoint[] points) => new(Eur, Usd, points, false);

    [Fact]
    public void Of_NoSeriesOrEmpty_IsBanner()
    {
        Assert.Equal(PairHeroStamp.Banner, PairHeroStamp.Of(null));
        Assert.Equal(PairHeroStamp.Banner, PairHeroStamp.Of(Series()));
    }

    [Fact]
    public void Of_UsesCountLastDateAndLastRate_WhateverTheOrder()
    {
        string stamp = PairHeroStamp.Of(Series(new RatePoint(Day, 1.25), new RatePoint(Day.AddDays(-1), 1.2)));

        Assert.Equal("2|2026-11-30|1.25", stamp);
    }

    [Fact]
    public void Of_ChangesWithANewPoint()
    {
        RateSeries before = Series(new RatePoint(Day.AddDays(-1), 1.2));
        RateSeries after = Series(new RatePoint(Day.AddDays(-1), 1.2), new RatePoint(Day, 1.2));

        Assert.NotEqual(PairHeroStamp.Of(before), PairHeroStamp.Of(after));
    }

    [Fact]
    public void DateOf_LastDateOtherwiseToday()
    {
        Assert.Equal(Day, PairHeroStamp.DateOf(null, Day));
        Assert.Equal(Day.AddDays(-3), PairHeroStamp.DateOf(Series(new RatePoint(Day.AddDays(-5), 1), new RatePoint(Day.AddDays(-3), 1)), Day));
    }
}
