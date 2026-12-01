using xRate.Core.Models;
using xRate.Core.Services;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Services;

/// <summary><see cref="CurrencyService.RefreshIfStaleAsync"/> (phase 7, T3). Aucun appel réseau réel.</summary>
public class CurrencyServiceRefreshIfStaleTests
{
    private const string RatesBody = """
        [
          { "date": "2026-11-27", "base": "EUR", "quote": "GBP", "rate": 0.85 },
          { "date": "2026-11-27", "base": "EUR", "quote": "USD", "rate": 1.05 }
        ]
        """;

    private static readonly DateTimeOffset Start = new(2026, 11, 29, 17, 0, 0, TimeSpan.Zero);

    private static CurrencyService CreateService(
        string cachePath, FakeHttpHandler handler, ManualTimeProvider clock, bool online = true)
        => new(cachePath, handler.CreateClient(), () => online, clock);

    private static void WriteCache(string path, DateTimeOffset lastUpdate) =>
        File.WriteAllText(path, $$"""{ "LastUpdate": "{{lastUpdate:O}}", "Rates": { "EUR": 1, "USD": 1.1 } }""");

    [Fact]
    public async Task FreshCache_DoesNotCallNetwork_ReturnsLastStatus()
    {
        using var temp = new TempDirectory();
        string cachePath = temp.File("rates_all.json");
        WriteCache(cachePath, Start - TimeSpan.FromMinutes(10));
        var handler = new FakeHttpHandler { Body = RatesBody };
        var service = CreateService(cachePath, handler, new ManualTimeProvider(Start));

        var status = await service.RefreshIfStaleAsync(TestContext.Current.CancellationToken);

        Assert.Equal(SyncStatus.Ok, status);
        Assert.Equal(0, handler.CallCount);
        Assert.Equal(1.1, service.GetCachedConversion("EUR", "USD")!.Rates![0].Rate, precision: 10);
    }

    [Fact]
    public async Task StaleCache_RefreshesOnce_AndPublishesNewRates()
    {
        using var temp = new TempDirectory();
        string cachePath = temp.File("rates_all.json");
        WriteCache(cachePath, Start - TimeSpan.FromHours(2));
        var handler = new FakeHttpHandler { Body = RatesBody };
        var service = CreateService(cachePath, handler, new ManualTimeProvider(Start));
        var ct = TestContext.Current.CancellationToken;

        Assert.Equal(SyncStatus.Ok, await service.RefreshIfStaleAsync(ct));
        Assert.Equal(1, handler.CallCount);
        Assert.Equal(Start.UtcDateTime, service.LastSyncUtc);
        Assert.Equal(1.05, service.GetCachedConversion("EUR", "USD")!.Rates![0].Rate, precision: 10);

        // Désormais frais : un second appel ne touche plus au réseau.
        Assert.Equal(SyncStatus.Ok, await service.RefreshIfStaleAsync(ct));
        Assert.Equal(1, handler.CallCount);
    }

    [Fact]
    public async Task ConcurrentCalls_ShareASingleRefresh()
    {
        using var temp = new TempDirectory();
        var gate = new TaskCompletionSource();
        var handler = new FakeHttpHandler { Body = RatesBody, Gate = gate.Task };
        var service = CreateService(temp.File("rates_all.json"), handler, new ManualTimeProvider(Start));
        var ct = TestContext.Current.CancellationToken;

        var calls = Enumerable.Range(0, 5).Select(_ => service.RefreshIfStaleAsync(ct)).ToArray();
        var forced = service.ForceRefreshAsync(ct);
        Assert.True(service.IsSyncing);

        gate.SetResult();
        var statuses = await Task.WhenAll(calls.Append(forced));

        Assert.All(statuses, s => Assert.Equal(SyncStatus.Ok, s));
        Assert.Equal(1, handler.CallCount);
        Assert.False(service.IsSyncing);
    }

    [Fact]
    public async Task StaleCache_Offline_ReturnsOfflineWithoutNetwork_AndKeepsCache()
    {
        using var temp = new TempDirectory();
        string cachePath = temp.File("rates_all.json");
        WriteCache(cachePath, Start - TimeSpan.FromHours(3));
        string before = File.ReadAllText(cachePath);
        var handler = new FakeHttpHandler { Body = RatesBody };
        var service = CreateService(cachePath, handler, new ManualTimeProvider(Start), online: false);

        var status = await service.RefreshIfStaleAsync(TestContext.Current.CancellationToken);

        Assert.Equal(SyncStatus.Offline, status);
        Assert.Equal(SyncStatus.Offline, service.LastSyncStatus);
        Assert.Equal(0, handler.CallCount);
        Assert.Equal(before, File.ReadAllText(cachePath));
        Assert.Equal(1.1, service.GetCachedConversion("EUR", "USD")!.Rates![0].Rate, precision: 10);
    }

    [Fact]
    public async Task CallerCancellation_StopsWaitingOnly_SharedRefreshCompletes()
    {
        using var temp = new TempDirectory();
        var gate = new TaskCompletionSource();
        var handler = new FakeHttpHandler { Body = RatesBody, Gate = gate.Task };
        var service = CreateService(temp.File("rates_all.json"), handler, new ManualTimeProvider(Start));
        using var cts = new CancellationTokenSource();

        var cancelled = service.RefreshIfStaleAsync(cts.Token);
        var other = service.RefreshIfStaleAsync(TestContext.Current.CancellationToken);
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelled);
        gate.SetResult();
        Assert.Equal(SyncStatus.Ok, await other);
        Assert.Equal(1, handler.CallCount);
    }

    [Fact]
    public async Task AlreadyCancelledToken_Throws_WithoutNetwork()
    {
        using var temp = new TempDirectory();
        var handler = new FakeHttpHandler { Body = RatesBody };
        var service = CreateService(temp.File("rates_all.json"), handler, new ManualTimeProvider(Start));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.RefreshIfStaleAsync(new CancellationToken(canceled: true)));
        Assert.Equal(0, handler.CallCount);
    }
}
