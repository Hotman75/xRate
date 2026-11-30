using System.Net;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Currencies;

public class CurrencyCatalogTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    private static string CacheJson(DateTimeOffset fetchedAt, string currenciesJson) =>
        $$"""{ "fetchedAtUtc": "{{fetchedAt:O}}", "currencies": {{currenciesJson}} }""";

    private const string TwoEntries = """
        [
          { "iso_code": "EUR", "name": "Euro (cache)", "symbol": "€", "type": "currency" },
          { "iso_code": "USDT", "name": "Tether (cache)", "symbol": "USDT", "type": "crypto" }
        ]
        """;

    [Fact]
    public void NoCache_UsesBuiltInList()
    {
        using var temp = new TempDirectory();
        var catalog = new CurrencyCatalog(temp.File("currencies.json"), new FakeHttpHandler().CreateClient());

        Assert.False(catalog.IsFromApi);
        Assert.Null(catalog.LastFetchedUtc);
        Assert.Equal(CurrencyMapper.SupportedCurrencies.Count, catalog.All.Count);
        Assert.True(catalog.TryGet("usdt", out var usdt));
        Assert.Equal(CurrencyKind.Crypto, usdt.Kind);
        Assert.True(catalog.TryGet("EUR", out var eur));
        Assert.Equal("€", eur.Symbol);
        Assert.False(catalog.TryGet("ZZZ", out _));
        Assert.False(catalog.TryGet("not a code", out _));
    }

    [Fact]
    public async Task Refresh_ApiOk_LoadsFixtureAndWritesCache()
    {
        using var temp = new TempDirectory();
        string path = temp.File("currencies.json");
        var handler = new FakeHttpHandler { Body = CatalogFixtures.FrankfurterCurrencies };
        var catalog = new CurrencyCatalog(path, handler.CreateClient(), new ManualTimeProvider(Now));

        await catalog.RefreshAsync(CancellationToken.None);

        Assert.Equal(1, handler.CallCount);
        Assert.True(catalog.IsFromApi);
        Assert.Equal(Now, catalog.LastFetchedUtc);
        Assert.Equal(200, catalog.All.Count);
        Assert.Equal(161, catalog.All.Count(c => c.Kind == CurrencyKind.Fiat));
        Assert.Equal(4, catalog.All.Count(c => c.Kind == CurrencyKind.Metal));
        Assert.Equal(35, catalog.All.Count(c => c.Kind == CurrencyKind.Crypto));

        // Name and kind from the API, symbol from CurrencyMapper.
        Assert.True(catalog.TryGet("XAU", out var gold));
        Assert.Equal("Gold (Troy Ounce)", gold.Name);
        Assert.Equal(CurrencyKind.Metal, gold.Kind);
        Assert.Null(gold.Symbol);
        Assert.True(catalog.TryGet("USD", out var usd));
        Assert.Equal("$", usd.Symbol);
        // Code absent from the built-in list: kept, no symbol.
        Assert.True(catalog.TryGet("CMD", out var cmd));
        Assert.Null(cmd.Symbol);

        Assert.True(File.Exists(path));
        var reloaded = new CurrencyCatalog(path, new FakeHttpHandler().CreateClient(), new ManualTimeProvider(Now));
        Assert.True(reloaded.IsFromApi);
        Assert.Equal(200, reloaded.All.Count);
    }

    [Fact]
    public async Task Refresh_ApiOk_NoBuiltInCodeLostForV1Codes()
    {
        using var temp = new TempDirectory();
        var handler = new FakeHttpHandler { Body = CatalogFixtures.FrankfurterCurrencies };
        var catalog = new CurrencyCatalog(temp.File("currencies.json"), handler.CreateClient(), new ManualTimeProvider(Now));

        await catalog.RefreshAsync(CancellationToken.None);

        var missing = CurrencyMapper.SupportedCurrencies
            .Where(c => !catalog.TryGet(c.IsoCode, out _))
            .Select(c => c.IsoCode)
            .ToList();
        Assert.Empty(missing);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("{ not json")]
    [InlineData("""[{ "iso_code": "1", "name": "bad" }, null]""")]
    [InlineData("null")]
    public async Task Refresh_EmptyOrCorruptedApiResponse_KeepsBuiltInList(string body)
    {
        using var temp = new TempDirectory();
        string path = temp.File("currencies.json");
        var handler = new FakeHttpHandler { Body = body };
        var catalog = new CurrencyCatalog(path, handler.CreateClient(), new ManualTimeProvider(Now));

        await catalog.RefreshAsync(CancellationToken.None);

        Assert.Equal(1, handler.CallCount);
        Assert.False(catalog.IsFromApi);
        Assert.Equal(CurrencyMapper.SupportedCurrencies.Count, catalog.All.Count);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task Refresh_HttpError_NeverThrowsAndKeepsList()
    {
        using var temp = new TempDirectory();
        var handler = new FakeHttpHandler { StatusCode = HttpStatusCode.ServiceUnavailable, Body = "" };
        var catalog = new CurrencyCatalog(temp.File("currencies.json"), handler.CreateClient(), new ManualTimeProvider(Now));

        await catalog.RefreshAsync(CancellationToken.None);

        Assert.False(catalog.IsFromApi);
        Assert.True(catalog.TryGet("EUR", out _));
    }

    [Fact]
    public async Task Refresh_Cancelled_NeverThrows()
    {
        using var temp = new TempDirectory();
        var catalog = new CurrencyCatalog(temp.File("currencies.json"), new FakeHttpHandler().CreateClient());

        await catalog.RefreshAsync(new CancellationToken(canceled: true));

        Assert.False(catalog.IsFromApi);
    }

    [Fact]
    public async Task Refresh_AfterFailure_WaitsBeforeRetrying()
    {
        using var temp = new TempDirectory();
        var clock = new ManualTimeProvider(Now);
        var handler = new FakeHttpHandler { StatusCode = HttpStatusCode.ServiceUnavailable, Body = "" };
        var catalog = new CurrencyCatalog(temp.File("currencies.json"), handler.CreateClient(), clock);

        await catalog.RefreshAsync(CancellationToken.None);
        await catalog.RefreshAsync(CancellationToken.None);
        Assert.Equal(1, handler.CallCount);

        clock.Advance(CurrencyCatalog.RetryAfterFailure);
        handler.StatusCode = HttpStatusCode.OK;
        handler.Body = CatalogFixtures.FrankfurterCurrencies;
        await catalog.RefreshAsync(CancellationToken.None);

        Assert.Equal(2, handler.CallCount);
        Assert.True(catalog.IsFromApi);
    }

    [Fact]
    public async Task FreshCache_IsUsedWithoutNetwork()
    {
        using var temp = new TempDirectory();
        string path = temp.File("currencies.json");
        File.WriteAllText(path, CacheJson(Now - TimeSpan.FromDays(6), TwoEntries));
        var handler = new FakeHttpHandler { Body = CatalogFixtures.FrankfurterCurrencies };
        var catalog = new CurrencyCatalog(path, handler.CreateClient(), new ManualTimeProvider(Now));

        await catalog.RefreshAsync(CancellationToken.None);

        Assert.Equal(0, handler.CallCount);
        Assert.True(catalog.IsFromApi);
        Assert.Equal(2, catalog.All.Count);
        Assert.True(catalog.TryGet("USDT", out var usdt));
        Assert.Equal("Tether (cache)", usdt.Name);
    }

    [Fact]
    public async Task StaleCache_IsUsedThenRefreshed()
    {
        using var temp = new TempDirectory();
        string path = temp.File("currencies.json");
        File.WriteAllText(path, CacheJson(Now - CurrencyCatalog.RefreshInterval, TwoEntries));
        var handler = new FakeHttpHandler { Body = CatalogFixtures.FrankfurterCurrencies };
        var catalog = new CurrencyCatalog(path, handler.CreateClient(), new ManualTimeProvider(Now));

        Assert.Equal(2, catalog.All.Count);

        await catalog.RefreshAsync(CancellationToken.None);

        Assert.Equal(1, handler.CallCount);
        Assert.Equal(200, catalog.All.Count);
        Assert.Equal(Now, catalog.LastFetchedUtc);
    }

    [Fact]
    public async Task StaleCache_ApiFails_KeepsCachedList()
    {
        using var temp = new TempDirectory();
        string path = temp.File("currencies.json");
        File.WriteAllText(path, CacheJson(Now - TimeSpan.FromDays(30), TwoEntries));
        var handler = new FakeHttpHandler { Body = "[]" };
        var catalog = new CurrencyCatalog(path, handler.CreateClient(), new ManualTimeProvider(Now));

        await catalog.RefreshAsync(CancellationToken.None);

        Assert.Equal(1, handler.CallCount);
        Assert.Equal(2, catalog.All.Count);
        Assert.True(catalog.IsFromApi);
    }

    [Fact]
    public async Task CacheInFuture_IsConsideredStale()
    {
        using var temp = new TempDirectory();
        string path = temp.File("currencies.json");
        File.WriteAllText(path, CacheJson(Now + TimeSpan.FromDays(1), TwoEntries));
        var handler = new FakeHttpHandler { Body = CatalogFixtures.FrankfurterCurrencies };
        var catalog = new CurrencyCatalog(path, handler.CreateClient(), new ManualTimeProvider(Now));

        await catalog.RefreshAsync(CancellationToken.None);

        Assert.Equal(1, handler.CallCount);
    }

    [Theory]
    [InlineData("{ corrupted")]
    [InlineData("""{ "fetchedAtUtc": "2026-11-29T00:00:00Z", "currencies": [] }""")]
    [InlineData("""{ "fetchedAtUtc": "2026-11-29T00:00:00Z" }""")]
    [InlineData("")]
    public void CorruptedOrEmptyCache_FallsBackToBuiltInList(string content)
    {
        using var temp = new TempDirectory();
        string path = temp.File("currencies.json");
        File.WriteAllText(path, content);

        var catalog = new CurrencyCatalog(path, new FakeHttpHandler().CreateClient(), new ManualTimeProvider(Now));

        Assert.False(catalog.IsFromApi);
        Assert.Equal(CurrencyMapper.SupportedCurrencies.Count, catalog.All.Count);
    }

    [Fact]
    public async Task Refresh_ReloadsCacheWrittenByOtherProcess()
    {
        using var temp = new TempDirectory();
        string path = temp.File("currencies.json");
        var handler = new FakeHttpHandler { Body = CatalogFixtures.FrankfurterCurrencies };
        var catalog = new CurrencyCatalog(path, handler.CreateClient(), new ManualTimeProvider(Now));

        File.WriteAllText(path, CacheJson(Now - TimeSpan.FromHours(1), TwoEntries));
        await catalog.RefreshAsync(CancellationToken.None);

        Assert.Equal(0, handler.CallCount);
        Assert.Equal(2, catalog.All.Count);
    }

    [Fact]
    public async Task ApiEntryWithoutTypeOrName_UsesBuiltInValues()
    {
        using var temp = new TempDirectory();
        var handler = new FakeHttpHandler
        {
            Body = """[{ "iso_code": "xau" }, { "iso_code": "QQQ", "type": "weird" }, { "iso_code": "XAU", "name": "dup" }]"""
        };
        var catalog = new CurrencyCatalog(temp.File("currencies.json"), handler.CreateClient(), new ManualTimeProvider(Now));

        await catalog.RefreshAsync(CancellationToken.None);

        Assert.Equal(2, catalog.All.Count);
        Assert.True(catalog.TryGet("XAU", out var gold));
        Assert.Equal("Gold Ounce", gold.Name);
        Assert.Equal(CurrencyKind.Metal, gold.Kind);
        Assert.True(catalog.TryGet("QQQ", out var unknown));
        Assert.Equal("QQQ", unknown.Name);
        Assert.Equal(CurrencyKind.Fiat, unknown.Kind);
    }
}
