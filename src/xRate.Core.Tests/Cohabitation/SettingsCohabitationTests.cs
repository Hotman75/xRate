using System.Globalization;
using xRate.Core.Helpers;
using xRate.Core.Services;
using xRate.Core.Settings;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Cohabitation;

/// <summary>
/// Phase 10.5 : settings.json partagé entre la v2 (<see cref="SettingsService"/>, utilisé par <c>DefaultPairStore</c> et
/// l'extension v2) et l'ancienne extension 1.0.2 (<see cref="LegacyExtensionSimulator"/>, <see cref="V1Reader"/>).
/// <c>DefaultPairStore</c> (xRate.App, non testable ici) n'ajoute que <c>CurrencyCode.TryParse</c> : testé au niveau Core.
/// </summary>
public sealed class SettingsCohabitationTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 10, 0, 0, TimeSpan.Zero);

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private string SettingsPath => _temp.File("settings.json");

    [Fact]
    public void Simulator_WritesTheV1Format_ByteIdenticalToTheFixture()
    {
        // Fidelity of the simulator: same bytes as the reconstructed 1.0.2 file.
        Assert.Equal(File.ReadAllText(V1Fixtures.PathOf(V1Fixtures.Settings)), LegacyExtensionSimulator.SerializeSettings("GBP", "JPY"));
        Assert.Equal(File.ReadAllText(V1Fixtures.PathOf(V1Fixtures.SettingsUsdt)), LegacyExtensionSimulator.SerializeSettings("USDT", "EUR"));
    }

    [Fact]
    public async Task V2Write_IsByteIdenticalToV1_AndReadByTheV1Reader()
    {
        await new SettingsService(SettingsPath).SaveSettingsAsync(new UserSettings { DefaultFrom = "GBP", DefaultTo = "JPY" });

        Assert.Equal(V1Fixtures.Bytes(V1Fixtures.Settings), File.ReadAllBytes(SettingsPath));
        var v1 = V1Reader.ReadSettings(SettingsPath);
        Assert.Equal(("GBP", "JPY"), (v1.DefaultFrom, v1.DefaultTo));
    }

    [Fact]
    public async Task V1Write_IsReadByV2()
    {
        Assert.True(await LegacyExtensionSimulator.SaveSettingsAsync(SettingsPath, "CHF", "CAD"));

        var v2 = new SettingsService(SettingsPath).GetSettings(forceReload: true);

        Assert.Equal(("CHF", "CAD"), (v2.DefaultFrom, v2.DefaultTo));
    }

    [Fact]
    public async Task FourLetterCode_WrittenByV2_FrozenBehavior()
    {
        // Q4 (default: unchanged). The v2 writes USDT as is; the v1 reader (no validation) reads it without error;
        // the v2 keeps it (known code); the migration takes it as the source.
        await new SettingsService(SettingsPath).SaveSettingsAsync(new UserSettings { DefaultFrom = "USDT", DefaultTo = "EUR" });

        Assert.Equal(V1Fixtures.Bytes(V1Fixtures.SettingsUsdt), File.ReadAllBytes(SettingsPath));

        var v1 = V1Reader.ReadSettings(SettingsPath);
        Assert.Equal(("USDT", "EUR"), (v1.DefaultFrom, v1.DefaultTo));

        var v2 = new SettingsService(SettingsPath).GetSettings(forceReload: true);
        Assert.Equal(("USDT", "EUR"), (v2.DefaultFrom, v2.DefaultTo));

        var prefs = new PreferencesService(_temp.File("preferences.json"), SettingsPath, new ManualTimeProvider(Now), new RegionInfo("FR")).Current;
        Assert.Equal("USDT", prefs.SourceCurrency);
        Assert.Equal("EUR", prefs.Favorites[0]);
        Assert.Equal(V1Fixtures.Bytes(V1Fixtures.SettingsUsdt), File.ReadAllBytes(SettingsPath));
    }

    [Fact]
    public async Task LegacyPartialWrite_DuringV2Read_NoException_NoDurableLoss()
    {
        await LegacyExtensionSimulator.SaveSettingsAsync(SettingsPath, "GBP", "JPY");
        var service = new SettingsService(SettingsPath);

        using (var pending = LegacyExtensionSimulator.BeginSettingsWrite(SettingsPath, "CHF", "CAD", writtenBytes: 25))
        {
            // Transient: the truncated file reads as the EUR / USD defaults (frozen, unchanged behavior).
            var during = service.GetSettings(forceReload: true);
            Assert.Equal(("EUR", "USD"), (during.DefaultFrom, during.DefaultTo));

            pending.Complete();
        }

        var after = service.GetSettings(forceReload: true);
        Assert.Equal(("CHF", "CAD"), (after.DefaultFrom, after.DefaultTo));
        Assert.Equal(LegacyExtensionSimulator.SerializeSettings("CHF", "CAD"), File.ReadAllText(SettingsPath));
    }

    [Fact]
    public async Task LegacyWriterLoop_ConcurrentV2Reads_NeverThrow_LastValueWins()
    {
        const int iterations = 200;
        string[] codes = ["GBP", "JPY", "CHF", "CAD", "AUD"];
        await LegacyExtensionSimulator.SaveSettingsAsync(SettingsPath, "GBP", "JPY");
        var ct = TestContext.Current.CancellationToken;
        using var stop = new CancellationTokenSource();

        var writer = Task.Run(async () =>
        {
            for (int i = 0; i < iterations; i++)
                await LegacyExtensionSimulator.SaveSettingsAsync(SettingsPath, codes[i % codes.Length], codes[(i + 1) % codes.Length]);
            stop.Cancel();
        }, ct);

        int reads = 0;
        var reader = Task.Run(() =>
        {
            var service = new SettingsService(SettingsPath);
            while (!stop.IsCancellationRequested)
            {
                var s = service.GetSettings(forceReload: true);
                Assert.True(CurrencyService.IsValidCurrencyCode(s.DefaultFrom));
                Assert.True(CurrencyService.IsValidCurrencyCode(s.DefaultTo));
                reads++;
            }
        }, ct);

        await Task.WhenAll(writer, reader);

        Assert.True(reads > 0);
        int last = iterations - 1;
        var final = new SettingsService(SettingsPath).GetSettings(forceReload: true);
        Assert.Equal((codes[last % codes.Length], codes[(last + 1) % codes.Length]), (final.DefaultFrom, final.DefaultTo));
        Assert.Empty(Directory.GetFiles(_temp.Path, ".*.tmp"));
    }

    [Fact]
    public async Task V2Write_WhileLegacyReaderHoldsTheFile_IsLostSilently()
    {
        // Lot 0 risk (2), documented as is: AtomicFile gives up after its retries without error, SettingsService keeps the
        // new value in memory only. See AtomicFileContentionTests for the AtomicFile level.
        await LegacyExtensionSimulator.SaveSettingsAsync(SettingsPath, "GBP", "JPY");
        byte[] before = File.ReadAllBytes(SettingsPath);
        var service = new SettingsService(SettingsPath);

        using (LegacyExtensionSimulator.OpenForReadLikeV1(SettingsPath))
        {
            await service.SaveSettingsAsync(new UserSettings { DefaultFrom = "CHF", DefaultTo = "CAD" });
        }

        Assert.Equal(("CHF", "CAD"), (service.GetSettings().DefaultFrom, service.GetSettings().DefaultTo));
        Assert.Equal(before, File.ReadAllBytes(SettingsPath));
        var reloaded = service.GetSettings(forceReload: true);
        Assert.Equal(("GBP", "JPY"), (reloaded.DefaultFrom, reloaded.DefaultTo));
        Assert.Empty(Directory.GetFiles(_temp.Path, ".*.tmp"));
        Assert.True(AtomicFile.TryReadAllText(SettingsPath, out _));
    }
}
