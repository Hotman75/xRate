using xRate.Core.Models;
using xRate.Core.Rates;

namespace xRate.Core.Tests.Rates;

/// <summary>Cache ETag en mémoire, borné.</summary>
public class EtagCacheTests
{
    private static RateResponse[] Body(double rate) => [new RateResponse { Date = "2026-11-30", Base = "EUR", Quote = "USD", Rate = rate }];

    [Fact]
    public void Store_ThenTryGet_ReturnsEtagAndBody()
    {
        var cache = new EtagCache();
        var body = Body(1.1);

        cache.Store("rates", "\"abc\"", body);

        Assert.True(cache.TryGet("rates", out var entry));
        Assert.Equal("\"abc\"", entry.ETag);
        Assert.Same(body, entry.Body);
    }

    [Fact]
    public void TryGet_UnknownUrl_ReturnsFalse()
    {
        Assert.False(new EtagCache().TryGet("rates", out _));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Store_WithoutEtag_RemovesPreviousEntry(string? etag)
    {
        var cache = new EtagCache();
        cache.Store("rates", "\"abc\"", Body(1.1));

        cache.Store("rates", etag, Body(1.2));

        Assert.False(cache.TryGet("rates", out _));
    }

    [Fact]
    public void Store_SameUrl_ReplacesEntry()
    {
        var cache = new EtagCache();
        cache.Store("rates", "\"v1\"", Body(1.1));
        cache.Store("rates", "\"v2\"", Body(1.2));

        Assert.True(cache.TryGet("rates", out var entry));
        Assert.Equal("\"v2\"", entry.ETag);
        Assert.Equal(1.2, entry.Body[0].Rate);
    }

    [Fact]
    public void Store_BeyondMaxEntries_ClearsTheCache()
    {
        var cache = new EtagCache();
        for (int i = 0; i < EtagCache.MaxEntries; i++) cache.Store($"url{i}", "\"e\"", Body(1));

        Assert.True(cache.TryGet("url0", out _));

        cache.Store("one-more", "\"e\"", Body(1));

        Assert.False(cache.TryGet("url0", out _));
        Assert.True(cache.TryGet("one-more", out _));
    }

    [Fact]
    public void Store_ExistingUrlWhenFull_DoesNotClear()
    {
        var cache = new EtagCache();
        for (int i = 0; i < EtagCache.MaxEntries; i++) cache.Store($"url{i}", "\"e\"", Body(1));

        cache.Store("url5", "\"e2\"", Body(2));

        Assert.True(cache.TryGet("url0", out _));
    }
}
