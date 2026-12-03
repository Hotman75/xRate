using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>Phase 11 T22 : cache LRU des séries de la carte graphe pendant la session.</summary>
public sealed class ChartSeriesCacheTests
{
    private static readonly CurrencyCode Eur = CurrencyCode.Parse("EUR");

    private static ChartLoadKey Key(string quote, HistoryRange range = HistoryRange.Month, DateOnly? from = null, DateOnly? to = null) =>
        new(Eur, CurrencyCode.Parse(quote), range, from, to);

    private static RateSeries Series(string quote, string @base = "EUR") =>
        new(CurrencyCode.Parse(@base), CurrencyCode.Parse(quote), [new RatePoint(new DateOnly(2026, 11, 1), 1.1)], false);

    [Fact]
    public void SetThenGet_ReturnsTheSeries()
    {
        var cache = new ChartSeriesCache();
        var series = Series("USD");

        Assert.True(cache.Set(Key("USD"), series));

        Assert.True(cache.TryGet(Key("USD"), out var found));
        Assert.Same(series, found);
        Assert.False(cache.TryGet(Key("USD", HistoryRange.Year), out _));
        Assert.False(cache.TryGet(Key("USD", HistoryRange.Month, new DateOnly(2026, 1, 1), new DateOnly(2026, 2, 1)), out _));
        Assert.Equal(ChartSeriesCache.DefaultCapacity, cache.Capacity);
    }

    [Fact]
    public void Set_RefusesASeriesOfAnotherPair()
    {
        var cache = new ChartSeriesCache();

        Assert.False(cache.Set(Key("USD"), Series("GBP")));
        Assert.False(cache.Set(Key("USD"), Series("USD", @base: "CHF")));
        Assert.Equal(0, cache.Count);
    }

    [Fact]
    public void Set_SameKey_ReplacesTheSeries()
    {
        var cache = new ChartSeriesCache();
        var newer = Series("USD");
        cache.Set(Key("USD"), Series("USD"));

        cache.Set(Key("USD"), newer);

        Assert.Equal(1, cache.Count);
        Assert.True(cache.TryGet(Key("USD"), out var found));
        Assert.Same(newer, found);
    }

    [Fact]
    public void BeyondCapacity_DropsTheLeastRecentlyUsed()
    {
        var cache = new ChartSeriesCache(capacity: 2);
        cache.Set(Key("USD"), Series("USD"));
        cache.Set(Key("GBP"), Series("GBP"));
        Assert.True(cache.TryGet(Key("USD"), out _)); // USD used again: GBP is now the oldest.

        cache.Set(Key("JPY"), Series("JPY"));

        Assert.Equal(2, cache.Count);
        Assert.True(cache.TryGet(Key("USD"), out _));
        Assert.True(cache.TryGet(Key("JPY"), out _));
        Assert.False(cache.TryGet(Key("GBP"), out _));
    }

    [Fact]
    public void Clear_ForgetsEverything()
    {
        var cache = new ChartSeriesCache();
        cache.Set(Key("USD"), Series("USD"));
        cache.Set(Key("GBP"), Series("GBP"));

        cache.Clear();

        Assert.Equal(0, cache.Count);
        Assert.False(cache.TryGet(Key("USD"), out _));
    }

    [Fact]
    public void Ctor_RejectsAnEmptyCapacity()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ChartSeriesCache(0));
    }
}
