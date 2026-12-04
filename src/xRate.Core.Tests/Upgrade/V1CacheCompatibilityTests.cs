using xRate.Core.Rates;
using xRate.Core.Services;
using xRate.Core.Tests.Cohabitation;
using xRate.Core.Tests.Rates;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Upgrade;

/// <summary>
/// Phase 10.4 : format de rates_all.json entre versions. Cache v1 (sans RatesDate ni Source) lu par la v2,
/// cache écrit par la v2 relu par les lecteurs v1, et réécriture v1 qui efface RatesDate / Source (risque 4 du lot 0,
/// comportement figé). Aucun appel réseau réel.
/// </summary>
public sealed class V1CacheCompatibilityTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 10, 0, 0, TimeSpan.Zero);

    /// <summary>LastUpdate des fixtures : 2026-11-30T09:15:42.6344839+01:00.</summary>
    private static readonly DateTime FixtureLastUpdateUtc =
        new DateTimeOffset(2026, 11, 30, 9, 15, 42, TimeSpan.FromHours(1)).AddTicks(6344839).UtcDateTime;

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private string CachePath => _temp.File("rates_all.json");

    private CurrencyService CreateOffline(FakeRateProvider? provider = null) =>
        new(CachePath, provider ?? new FakeRateProvider(), () => false, new ManualTimeProvider(Now));

    [Fact]
    public void LegacyExtensionCache_WithoutRatesDateOrSource_IsReadByV2()
    {
        V1Fixtures.CopyTo(V1Fixtures.RatesLegacyExt, CachePath);

        var service = CreateOffline();

        Assert.Null(service.RatesDate);
        Assert.Equal(RateSourceNames.Frankfurter, service.RatesSource);
        Assert.Equal(FixtureLastUpdateUtc, service.LastSyncUtc);
        var rates = service.GetCachedRates("EUR", ["USD", "USDT", "BTC"]);
        Assert.Equal(1.0968, rates["USD"], 4);
        Assert.Equal(1.0978, rates["USDT"], 4);
        Assert.Equal(1.8234E-05, rates["BTC"], 9);
        var conversion = service.GetCachedConversion("GBP", "JPY");
        Assert.NotNull(conversion);
        Assert.Equal(174.88 / 0.83541, conversion.Rates![0].Rate, 6);
        Assert.Equal(V1Fixtures.Bytes(V1Fixtures.RatesLegacyExt), File.ReadAllBytes(CachePath));
    }

    [Fact]
    public void V1_2Cache_WithRatesDate_IsReadByV2()
    {
        V1Fixtures.CopyTo(V1Fixtures.RatesV12, CachePath);

        var service = CreateOffline();

        Assert.Equal(new DateOnly(2026, 11, 30), service.RatesDate);
        Assert.Equal(RateSourceNames.Frankfurter, service.RatesSource);
        Assert.Equal(FixtureLastUpdateUtc, service.LastSyncUtc);
        Assert.Equal(V1Fixtures.Bytes(V1Fixtures.RatesV12), File.ReadAllBytes(CachePath));
    }

    [Fact]
    public void V1Fixtures_AreReadableByTheV1Readers()
    {
        // Sanity check of the v1 reader DTOs against the reconstructed files.
        var legacy = V1Reader.ReadCache(V1Fixtures.PathOf(V1Fixtures.RatesLegacyExt));
        var v11 = V1Reader.ReadCacheV11(V1Fixtures.PathOf(V1Fixtures.RatesV12));

        Assert.NotNull(legacy);
        Assert.Equal(1.0968, legacy.Rates["USD"], 4);
        Assert.NotNull(v11);
        Assert.Equal(new DateOnly(2026, 11, 30), v11.RatesDate);
    }

    [Fact]
    public async Task CacheWrittenByV2_IsReadByV1Readers()
    {
        var provider = new FakeRateProvider(RateSourceNames.Fawaz)
        {
            Latest = (b, _) => FakeRateProvider.Snapshot(b.Value, RateSourceNames.Fawaz, new DateOnly(2026, 11, 29),
                ("USD", 1.1), ("JPY", 175.5), ("USDT", 1.101))
        };
        var service = new CurrencyService(CachePath, provider, () => true, new ManualTimeProvider(Now));

        Assert.Equal(Core.Models.SyncStatus.Ok, await service.ForceRefreshAsync(TestContext.Current.CancellationToken));
        string written = File.ReadAllText(CachePath);
        Assert.Contains("\"RatesDate\":\"2026-11-29\"", written);
        Assert.Contains("\"Source\":\"fawazahmed0\"", written);

        // Extension 1.0.2: ignores RatesDate and Source, reads LastUpdate (local time with offset) and the rates.
        var legacy = V1Reader.ReadCache(CachePath);
        Assert.NotNull(legacy);
        Assert.Equal(Now.UtcDateTime, legacy.LastUpdate.ToUniversalTime());
        Assert.Equal(1.0, legacy.Rates["EUR"]);
        Assert.Equal(1.1, legacy.Rates["USD"], 4);
        Assert.Equal(1.101, legacy.Rates["USDT"], 4);

        // v1.1 / app 1.2: also reads RatesDate.
        var v11 = V1Reader.ReadCacheV11(CachePath);
        Assert.NotNull(v11);
        Assert.Equal(new DateOnly(2026, 11, 29), v11.RatesDate);
        Assert.Equal(175.5, v11.Rates["JPY"], 4);
    }

    [Fact]
    public async Task V1RewriteOfV2Cache_DropsRatesDateAndSource_V2FallsBackToFrankfurter()
    {
        // Lot 0 risk (4), frozen: the old extension rewrites the cache in its own format.
        var provider = new FakeRateProvider(RateSourceNames.Fawaz)
        {
            Latest = (b, _) => FakeRateProvider.Snapshot(b.Value, RateSourceNames.Fawaz, new DateOnly(2026, 11, 29), ("USD", 1.1))
        };
        var writer = new CurrencyService(CachePath, provider, () => true, new ManualTimeProvider(Now));
        await writer.ForceRefreshAsync(TestContext.Current.CancellationToken);

        var later = Now.AddMinutes(10);
        Assert.True(await LegacyExtensionSimulator.SaveCacheAsync(CachePath, later.LocalDateTime,
            new Dictionary<string, double> { ["EUR"] = 1, ["USD"] = 1.2 }));
        File.SetLastWriteTimeUtc(CachePath, later.UtcDateTime);

        var reader = new CurrencyService(CachePath, new FakeRateProvider(), () => false, new ManualTimeProvider(later));

        Assert.Null(reader.RatesDate);
        Assert.Equal(RateSourceNames.Frankfurter, reader.RatesSource);
        Assert.Equal(later.UtcDateTime, reader.LastSyncUtc);
        Assert.Equal(1.2, reader.GetCachedRates("EUR", ["USD"])["USD"], 4);
    }
}
