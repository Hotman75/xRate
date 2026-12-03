using xRate.Core.Services;
using xRate.Core.Tests.Rates;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Cohabitation;

/// <summary>
/// Phase 10.5 : rates_all.json réécrit sans atomicité par l'ancienne extension pendant que la v2 le lit
/// (risque 5 du lot 0 : lecture partielle sans gravité). Ni exception ni perte durable : le dernier instantané valide
/// reste servi, le contenu complet est relu dès que la date du fichier change. Aucun appel réseau.
/// </summary>
public sealed class CacheCohabitationTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 10, 0, 0, TimeSpan.Zero);

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private string CachePath => _temp.File("rates_all.json");

    private CurrencyService CreateOffline() =>
        new(CachePath, new FakeRateProvider(), () => false, new ManualTimeProvider(Now));

    private static Dictionary<string, double> Rates(double usd) => new() { ["EUR"] = 1, ["USD"] = usd, ["GBP"] = 0.84 };

    [Fact]
    public async Task PartialLegacyWrite_DuringReload_KeepsLastSnapshot_ThenReadsTheFullFile()
    {
        await LegacyExtensionSimulator.SaveCacheAsync(CachePath, Now.AddHours(-2).LocalDateTime, Rates(1.1));
        File.SetLastWriteTimeUtc(CachePath, Now.AddHours(-2).UtcDateTime);
        var service = CreateOffline();
        Assert.Equal(1.1, service.GetCachedRates("EUR", ["USD"])["USD"], 4);

        using (var pending = LegacyExtensionSimulator.BeginCacheWrite(CachePath, Now.AddMinutes(-1).LocalDateTime, Rates(1.2), writtenBytes: 30))
        {
            File.SetLastWriteTimeUtc(CachePath, Now.AddHours(-1).UtcDateTime);

            var ex = Record.Exception(service.ReloadCacheIfFileChanged);

            Assert.Null(ex);
            Assert.Equal(1.1, service.GetCachedRates("EUR", ["USD"])["USD"], 4);
            pending.Complete();
        }
        File.SetLastWriteTimeUtc(CachePath, Now.AddMinutes(-1).UtcDateTime);

        service.ReloadCacheIfFileChanged();

        Assert.Equal(1.2, service.GetCachedRates("EUR", ["USD"])["USD"], 4);
        Assert.Equal(Now.AddMinutes(-1).UtcDateTime, service.LastSyncUtc);
    }

    [Fact]
    public void ServiceCreated_DuringPartialLegacyWrite_StartsEmpty_ThenReadsTheFullFile()
    {
        using (var pending = LegacyExtensionSimulator.BeginCacheWrite(CachePath, Now.AddMinutes(-1).LocalDateTime, Rates(1.3), writtenBytes: 30))
        {
            File.SetLastWriteTimeUtc(CachePath, Now.AddHours(-1).UtcDateTime);

            var service = CreateOffline();
            Assert.Empty(service.GetCachedRates("EUR", ["USD"]));
            Assert.Null(service.LastSyncUtc);

            pending.Complete();
            File.SetLastWriteTimeUtc(CachePath, Now.AddMinutes(-1).UtcDateTime);

            Assert.Equal(1.3, service.GetCachedRates("EUR", ["USD"])["USD"], 4);
        }
    }

    [Fact]
    public async Task LegacyWriterLoop_ConcurrentV2Reloads_NeverThrow_LastValueWins()
    {
        const int iterations = 150;
        await LegacyExtensionSimulator.SaveCacheAsync(CachePath, Now.AddHours(-3).LocalDateTime, Rates(1.0));
        var service = CreateOffline();
        var ct = TestContext.Current.CancellationToken;
        using var stop = new CancellationTokenSource();

        var writer = Task.Run(async () =>
        {
            for (int i = 1; i <= iterations; i++)
                await LegacyExtensionSimulator.SaveCacheAsync(CachePath, Now.AddHours(-3).AddSeconds(i).LocalDateTime, Rates(1.0 + i / 1000.0));
            stop.Cancel();
        }, ct);

        var reader = Task.Run(() =>
        {
            while (!stop.IsCancellationRequested)
            {
                service.ReloadCacheIfFileChanged();
                var rates = service.GetCachedRates("EUR", ["USD"]);
                // Never empty: a partial read keeps the previous snapshot.
                Assert.True(rates.TryGetValue("USD", out var usd) && usd >= 1.0);
            }
        }, ct);

        await Task.WhenAll(writer, reader);

        // Clock-independent: force a distinct file date so the last write is seen.
        File.SetLastWriteTimeUtc(CachePath, Now.UtcDateTime);
        service.ReloadCacheIfFileChanged();
        Assert.Equal(1.0 + iterations / 1000.0, service.GetCachedRates("EUR", ["USD"])["USD"], 6);
    }
}
