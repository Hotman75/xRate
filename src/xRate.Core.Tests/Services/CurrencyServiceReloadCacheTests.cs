using xRate.Core.Services;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Services;

/// <summary><see cref="CurrencyService.ReloadCacheIfFileChanged"/> (phase 7, résultat hors page). Aucun appel réseau.</summary>
public class CurrencyServiceReloadCacheTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 29, 17, 0, 0, TimeSpan.Zero);

    private static void WriteCache(string path, DateTimeOffset lastUpdate, double usd, DateTime stampUtc)
    {
        File.WriteAllText(path, $$"""{ "LastUpdate": "{{lastUpdate:O}}", "Rates": { "EUR": 1, "USD": {{usd.ToString(System.Globalization.CultureInfo.InvariantCulture)}} } }""");
        File.SetLastWriteTimeUtc(path, stampUtc);
    }

    [Fact]
    public void FileRewrittenByOtherProcess_StaleSnapshotReplaced()
    {
        using var temp = new TempDirectory();
        string cachePath = temp.File("rates_all.json");
        WriteCache(cachePath, Start - TimeSpan.FromHours(3), 1.1, new DateTime(2026, 11, 29, 14, 0, 0, DateTimeKind.Utc));
        var handler = new FakeHttpHandler();
        var service = new CurrencyService(cachePath, handler.CreateClient(), () => false, new ManualTimeProvider(Start));
        Assert.True(service.GetCachedConversion("EUR", "USD")!.IsStaleAt(Start.UtcDateTime));

        // Autre process : cache plus récent, nouveau taux, date de fichier différente.
        WriteCache(cachePath, Start - TimeSpan.FromMinutes(5), 1.2, new DateTime(2026, 11, 29, 16, 55, 0, DateTimeKind.Utc));

        service.ReloadCacheIfFileChanged();

        var reloaded = service.GetCachedConversion("EUR", "USD")!;
        Assert.Equal(1.2, reloaded.Rates![0].Rate, precision: 10);
        Assert.False(reloaded.IsStaleAt(Start.UtcDateTime));
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public void FileUnchanged_KeepsMemorySnapshot()
    {
        using var temp = new TempDirectory();
        string cachePath = temp.File("rates_all.json");
        var stamp = new DateTime(2026, 11, 29, 14, 0, 0, DateTimeKind.Utc);
        WriteCache(cachePath, Start - TimeSpan.FromHours(3), 1.1, stamp);
        var service = new CurrencyService(cachePath, new FakeHttpHandler().CreateClient(), () => false, new ManualTimeProvider(Start));

        // Contenu modifié mais même date de fichier : aucune relecture.
        WriteCache(cachePath, Start - TimeSpan.FromMinutes(5), 1.3, stamp);
        service.ReloadCacheIfFileChanged();

        Assert.Equal(1.1, service.GetCachedConversion("EUR", "USD")!.Rates![0].Rate, precision: 10);
    }
}
