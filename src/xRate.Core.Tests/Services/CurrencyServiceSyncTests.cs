using System.Net;
using xRate.Core.Models;
using xRate.Core.Services;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Services;

/// <summary>Données de « dernière synchro » exposées pour l'UI. Aucun appel réseau réel.</summary>
public class CurrencyServiceSyncTests
{
    private const string RatesBody = """
        [
          { "date": "2026-11-26", "base": "EUR", "quote": "GBP", "rate": 0.85 },
          { "date": "2026-11-27", "base": "EUR", "quote": "USD", "rate": 1.05 }
        ]
        """;

    private static readonly DateTimeOffset Start = new(2026, 11, 29, 17, 0, 0, TimeSpan.Zero);

    private static CurrencyService CreateService(
        string cachePath, FakeHttpHandler handler, ManualTimeProvider clock, bool online = true)
        => new(cachePath, handler.CreateClient(), () => online, clock);

    [Fact]
    public void OldCacheWithoutRatesDate_LoadsWithNullRatesDate()
    {
        using var temp = new TempDirectory();
        string cachePath = temp.File("rates_all.json");
        File.WriteAllText(cachePath, """{ "LastUpdate": "2026-11-29T18:00:00+01:00", "Rates": { "EUR": 1, "USD": 1.1 } }""");

        var service = new CurrencyService(cachePath);
        var expectedUtc = new DateTime(2026, 11, 29, 17, 0, 0, DateTimeKind.Utc);

        Assert.Null(service.RatesDate);
        Assert.Equal(expectedUtc, service.LastSyncUtc);

        var result = service.GetCachedConversion("EUR", "USD");
        Assert.NotNull(result);
        Assert.Equal(RateSource.Cache, result.Source);
        Assert.Null(result.RatesDate);
        Assert.Equal(expectedUtc, result.FetchedAtUtc);
    }

    [Fact]
    public void EmptyCache_HasNoSyncData()
    {
        using var temp = new TempDirectory();
        var service = CreateService(temp.File("missing.json"), new FakeHttpHandler(), new ManualTimeProvider(Start));

        Assert.Null(service.LastSyncUtc);
        Assert.Null(service.RatesDate);
        Assert.Equal(SyncStatus.Ok, service.LastSyncStatus);
        Assert.False(service.IsSyncing);
    }

    [Fact]
    public void StartingOffline_StatusIsOfflineImmediately()
    {
        using var temp = new TempDirectory();
        var service = CreateService(temp.File("missing.json"), new FakeHttpHandler(), new ManualTimeProvider(Start), online: false);

        Assert.Equal(SyncStatus.Offline, service.LastSyncStatus);
    }

    [Fact]
    public async Task ForceRefresh_AfterError_RetriesWithoutCooldown()
    {
        using var temp = new TempDirectory();
        var handler = new FakeHttpHandler { StatusCode = HttpStatusCode.ServiceUnavailable };
        var clock = new ManualTimeProvider(Start);
        var service = CreateService(temp.File("rates_all.json"), handler, clock);
        var ct = TestContext.Current.CancellationToken;

        Assert.Equal(SyncStatus.Error, await service.ForceRefreshAsync(ct));

        handler.StatusCode = HttpStatusCode.OK;
        handler.Body = RatesBody;
        clock.Advance(TimeSpan.FromSeconds(2));

        Assert.Equal(SyncStatus.Ok, await service.ForceRefreshAsync(ct));
        Assert.Equal(2, handler.CallCount);
    }

    [Fact]
    public async Task CacheDatedInTheFuture_IsReplacedByRefresh()
    {
        using var temp = new TempDirectory();
        string cachePath = temp.File("rates_all.json");
        File.WriteAllText(cachePath, """{ "LastUpdate": "2026-12-01T10:00:00Z", "Rates": { "EUR": 1, "USD": 1.1 } }""");
        var handler = new FakeHttpHandler { Body = RatesBody };
        var service = CreateService(cachePath, handler, new ManualTimeProvider(Start));

        var status = await service.ForceRefreshAsync(TestContext.Current.CancellationToken);

        Assert.Equal(SyncStatus.Ok, status);
        Assert.Equal(Start.UtcDateTime, service.LastSyncUtc);
        Assert.Equal(1.05, service.GetCachedConversion("EUR", "USD")!.Rates![0].Rate, precision: 10);
    }

    [Fact]
    public async Task ForceRefresh_PersistsRatesDate_AndNewInstanceReadsIt()
    {
        using var temp = new TempDirectory();
        string cachePath = temp.File("rates_all.json");
        var handler = new FakeHttpHandler { Body = RatesBody };
        var service = CreateService(cachePath, handler, new ManualTimeProvider(Start));

        var status = await service.ForceRefreshAsync(TestContext.Current.CancellationToken);

        Assert.Equal(SyncStatus.Ok, status);
        Assert.Equal(new DateOnly(2026, 11, 27), service.RatesDate);
        Assert.Equal(Start.UtcDateTime, service.LastSyncUtc);
        Assert.Contains("\"RatesDate\":\"2026-11-27\"", File.ReadAllText(cachePath));

        var reloaded = new CurrencyService(cachePath);
        Assert.Equal(new DateOnly(2026, 11, 27), reloaded.RatesDate);
        Assert.Equal(Start.UtcDateTime, reloaded.LastSyncUtc);

        var result = reloaded.GetCachedConversion("EUR", "USD");
        Assert.Equal(new DateOnly(2026, 11, 27), result!.RatesDate);
        Assert.Equal(Start.UtcDateTime, result.FetchedAtUtc);
    }

    [Fact]
    public async Task ForceRefresh_WithinCooldown_DoesNotCallNetwork()
    {
        using var temp = new TempDirectory();
        var handler = new FakeHttpHandler { Body = RatesBody };
        var clock = new ManualTimeProvider(Start);
        var service = CreateService(temp.File("rates_all.json"), handler, clock);
        var ct = TestContext.Current.CancellationToken;

        Assert.Equal(SyncStatus.Ok, await service.ForceRefreshAsync(ct));
        Assert.Equal(1, handler.CallCount);

        clock.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(SyncStatus.Ok, await service.ForceRefreshAsync(ct));
        Assert.Equal(1, handler.CallCount);

        clock.Advance(TimeSpan.FromSeconds(25));
        Assert.Equal(SyncStatus.Ok, await service.ForceRefreshAsync(ct));
        Assert.Equal(2, handler.CallCount);
    }

    [Fact]
    public async Task ForceRefresh_WhileRefreshing_JoinsInflightRefresh()
    {
        using var temp = new TempDirectory();
        var gate = new TaskCompletionSource();
        var handler = new FakeHttpHandler { Body = RatesBody, Gate = gate.Task };
        var service = CreateService(temp.File("rates_all.json"), handler, new ManualTimeProvider(Start));
        int events = 0;
        service.SyncStateChanged += (_, _) => Interlocked.Increment(ref events);
        var ct = TestContext.Current.CancellationToken;

        var first = service.ForceRefreshAsync(ct);
        var second = service.ForceRefreshAsync(ct);
        Assert.True(service.IsSyncing);

        gate.SetResult();
        var statuses = await Task.WhenAll(first, second);

        Assert.All(statuses, s => Assert.Equal(SyncStatus.Ok, s));
        Assert.Equal(1, handler.CallCount);
        Assert.False(service.IsSyncing);
        Assert.Equal(2, Volatile.Read(ref events));
    }

    [Fact]
    public async Task ForceRefresh_Offline_ReturnsOfflineWithoutNetwork()
    {
        using var temp = new TempDirectory();
        var handler = new FakeHttpHandler { Body = RatesBody };
        var service = CreateService(temp.File("rates_all.json"), handler, new ManualTimeProvider(Start), online: false);

        var status = await service.ForceRefreshAsync(TestContext.Current.CancellationToken);

        Assert.Equal(SyncStatus.Offline, status);
        Assert.Equal(SyncStatus.Offline, service.LastSyncStatus);
        Assert.Equal(0, handler.CallCount);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, RatesBody)]
    [InlineData(HttpStatusCode.OK, "[]")]
    [InlineData(HttpStatusCode.OK, """[{ "date": "2026-11-27", "quote": "USD", "rate": 0 }]""")]
    public async Task ForceRefresh_FailureOrEmptyResponse_ReturnsErrorAndKeepsCache(HttpStatusCode code, string body)
    {
        using var temp = new TempDirectory();
        string cachePath = temp.File("rates_all.json");
        const string existing = """{ "LastUpdate": "2026-11-29T10:00:00Z", "RatesDate": "2026-11-28", "Rates": { "EUR": 1, "USD": 1.1 } }""";
        File.WriteAllText(cachePath, existing);
        var handler = new FakeHttpHandler { StatusCode = code, Body = body };
        var service = CreateService(cachePath, handler, new ManualTimeProvider(Start));

        var status = await service.ForceRefreshAsync(TestContext.Current.CancellationToken);

        Assert.Equal(SyncStatus.Error, status);
        Assert.Equal(SyncStatus.Error, service.LastSyncStatus);
        Assert.Equal(existing, File.ReadAllText(cachePath));
        Assert.Equal(new DateOnly(2026, 11, 28), service.RatesDate);
        Assert.Equal(1.1, service.GetCachedConversion("EUR", "USD")!.Rates![0].Rate, precision: 10);
    }

    [Fact]
    public async Task GetConversion_Offline_FallsBackToCacheWithOfflineStatus()
    {
        using var temp = new TempDirectory();
        string cachePath = temp.File("rates_all.json");
        File.WriteAllText(cachePath, """{ "LastUpdate": "2026-11-29T10:00:00Z", "Rates": { "EUR": 1, "USD": 1.1 } }""");
        var handler = new FakeHttpHandler { Body = RatesBody };
        var service = CreateService(cachePath, handler, new ManualTimeProvider(Start), online: false);

        var result = await service.GetConversionAsync("EUR", "USD");

        Assert.NotNull(result);
        Assert.Equal(RateSource.Cache, result.Source);
        Assert.Equal(SyncStatus.Offline, result.Status);
        Assert.Equal(SyncStatus.Offline, service.LastSyncStatus);
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task GetConversion_HttpError_FallsBackToCacheWithErrorStatus()
    {
        using var temp = new TempDirectory();
        string cachePath = temp.File("rates_all.json");
        File.WriteAllText(cachePath, """{ "LastUpdate": "2026-11-29T10:00:00Z", "Rates": { "EUR": 1, "USD": 1.1 } }""");
        var handler = new FakeHttpHandler { StatusCode = HttpStatusCode.ServiceUnavailable };
        var service = CreateService(cachePath, handler, new ManualTimeProvider(Start));

        var result = await service.GetConversionAsync("EUR", "USD");

        Assert.NotNull(result);
        Assert.Equal(RateSource.Cache, result.Source);
        Assert.Equal(SyncStatus.Error, result.Status);
    }

    [Fact]
    public async Task GetConversion_SameCurrency_IsIdentityAndNeverStale()
    {
        using var temp = new TempDirectory();
        var service = new CurrencyService(temp.File("missing.json"));

        var result = await service.GetConversionAsync("EUR", "eur");

        Assert.Equal(RateSource.Identity, result!.Source);
        Assert.Equal(SyncStatus.Ok, result.Status);
        Assert.False(result.IsStale);
    }

    [Fact]
    public void IsStaleAt_DependsOnFetchedAtUtc()
    {
        var now = Start.UtcDateTime;

        Assert.False(new ConversionResult { Source = RateSource.Cache, FetchedAtUtc = now.AddMinutes(-10) }.IsStaleAt(now));
        Assert.False(new ConversionResult { Source = RateSource.Cache, FetchedAtUtc = now.AddMinutes(-59) }.IsStaleAt(now));
        Assert.True(new ConversionResult { Source = RateSource.Cache, FetchedAtUtc = now.AddMinutes(-60) }.IsStaleAt(now));
        Assert.True(new ConversionResult { Source = RateSource.Cache, FetchedAtUtc = null }.IsStaleAt(now));
        Assert.False(new ConversionResult { Source = RateSource.Live, FetchedAtUtc = now }.IsStaleAt(now));
        Assert.False(new ConversionResult { Source = RateSource.Cache, FetchedAtUtc = now.AddMinutes(4) }.IsStaleAt(now));
        Assert.True(new ConversionResult { Source = RateSource.Cache, FetchedAtUtc = now.AddMinutes(10) }.IsStaleAt(now));
        Assert.False(new ConversionResult { Source = RateSource.Identity }.IsStaleAt(now));
    }

    [Fact]
    public void IsStale_UsesCurrentTime()
    {
        Assert.False(new ConversionResult { Source = RateSource.Cache, FetchedAtUtc = DateTime.UtcNow }.IsStale);
        Assert.True(new ConversionResult { Source = RateSource.Cache, FetchedAtUtc = DateTime.UtcNow.AddHours(-2) }.IsStale);
    }
}
