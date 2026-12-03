using System.Globalization;
using xRate.Core.Hosting;
using xRate.Core.Services;
using xRate.Core.Settings;
using xRate.Core.Tests.Cohabitation;
using xRate.Core.Tests.Hosting;
using xRate.Core.Tests.Rates;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Upgrade;

/// <summary>
/// Phase 10.4, risque (1) du lot 0 : settings.json illisible au premier lancement v2 (vide, tronqué, null, mal typé,
/// souvent une écriture non atomique de l'ancienne extension en cours). La migration relit brièvement puis prend les
/// défauts régionaux, au lieu de graver EUR → [USD] comme s'il s'agissait du choix de l'utilisateur.
/// <see cref="SettingsService"/> garde son comportement (EUR / USD) pour ses autres appelants.
/// </summary>
[Collection(KnownCodesProviderCollection.Name)]
public sealed class V1CorruptSettingsTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 10, 0, 0, TimeSpan.Zero);

    private readonly Func<string, bool>? _previousProvider = CurrencyService.KnownCodesProvider;
    private readonly TempDirectory _temp = new();

    public void Dispose()
    {
        CurrencyService.KnownCodesProvider = _previousProvider;
        _temp.Dispose();
    }

    private PreferencesService CreateService(string region) =>
        new(_temp.File("preferences.json"), _temp.File("settings.json"), new ManualTimeProvider(Now), new RegionInfo(region));

    [Theory]
    [MemberData(nameof(V1Fixtures.UnreadableSettings), MemberType = typeof(V1Fixtures))]
    public void UnreadableSettings_Migration_UsesRegionalDefaults_FileUntouched(string fixture)
    {
        string settingsPath = V1Fixtures.CopyTo(fixture, _temp.File("settings.json"));
        var stamp = File.GetLastWriteTimeUtc(settingsPath);

        var prefs = CreateService("JP").Current;

        // Japan: JPY + regional suggestions, and not EUR + [USD] (SettingsService defaults).
        Assert.Equal("JPY", prefs.SourceCurrency);
        Assert.Equal(["USD", "EUR", "CNY"], prefs.Favorites);
        Assert.Equal(V1Fixtures.Bytes(fixture), File.ReadAllBytes(settingsPath));
        Assert.Equal(stamp, File.GetLastWriteTimeUtc(settingsPath));
        Assert.False(File.Exists(_temp.File("preferences.json")));
    }

    [Theory]
    [MemberData(nameof(V1Fixtures.UnreadableSettings), MemberType = typeof(V1Fixtures))]
    public void UnreadableSettings_SettingsService_StillReturnsEurUsd(string fixture)
    {
        // Unchanged behavior for the other callers (DefaultPairStore, Command Palette extension v2).
        string settingsPath = V1Fixtures.CopyTo(fixture, _temp.File("settings.json"));

        var settings = new SettingsService(settingsPath).GetSettings(forceReload: true);

        Assert.Equal("EUR", settings.DefaultFrom);
        Assert.Equal("USD", settings.DefaultTo);
    }

    [Theory]
    [MemberData(nameof(V1Fixtures.UnreadableSettings), MemberType = typeof(V1Fixtures))]
    public void LegacySettingsReader_UnreadableContent_IsNotParsed(string fixture)
    {
        Assert.False(LegacySettingsReader.TryParse(File.ReadAllText(V1Fixtures.PathOf(fixture)), out _));
    }

    [Fact]
    public void LegacySettingsReader_ReadableContent_IsValidatedLikeSettingsService()
    {
        Assert.True(LegacySettingsReader.TryParse(File.ReadAllText(V1Fixtures.PathOf(V1Fixtures.Settings)), out var v1));
        Assert.Equal(("GBP", "JPY"), (v1.DefaultFrom, v1.DefaultTo));

        // Readable but unknown codes: same EUR / USD replacement as SettingsService (behavior kept).
        Assert.True(LegacySettingsReader.TryParse("""{ "DefaultFrom": "ZZZ", "DefaultTo": "../x" }""", out var unknown));
        Assert.Equal(("EUR", "USD"), (unknown.DefaultFrom, unknown.DefaultTo));

        // Empty object: readable, v1 defaults (unchanged).
        Assert.True(LegacySettingsReader.TryParse("{}", out var empty));
        Assert.Equal(("EUR", "USD"), (empty.DefaultFrom, empty.DefaultTo));
    }

    [Fact]
    public void LegacySettingsReader_MissingFile_ReturnsNullWithoutWaiting()
    {
        var waits = new List<TimeSpan>();

        Assert.Null(ReadCountingWaits(_temp.File("settings.json"), waits));
        Assert.Empty(waits);
    }

    [Fact]
    public void LegacySettingsReader_StillUnreadable_GivesUpAfterTheRetries()
    {
        string settingsPath = V1Fixtures.CopyTo(V1Fixtures.SettingsTruncated, _temp.File("settings.json"));
        var waits = new List<TimeSpan>();

        Assert.Null(ReadCountingWaits(settingsPath, waits));

        // 5 reads, 4 waits growing with the attempt number (the frozen clock never exhausts the budget).
        Assert.Equal([Ms(50), Ms(100), Ms(150), Ms(200)], waits);
        Assert.Equal(V1Fixtures.Bytes(V1Fixtures.SettingsTruncated), File.ReadAllBytes(settingsPath));
    }

    [Fact]
    public void LegacySettingsReader_IoFailure_ReturnsNullWithoutParsingRetries()
    {
        string settingsPath = V1Fixtures.CopyTo(V1Fixtures.Settings, _temp.File("settings.json"));
        var waits = new List<TimeSpan>();

        // Locked file (no sharing): AtomicFile.TryReadAllText already retried, the reader does not wait again.
        using (new FileStream(settingsPath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.Null(ReadCountingWaits(settingsPath, waits));
        }

        Assert.Empty(waits);
    }

    [Fact]
    public void LegacySettingsReader_RetryBudget_CapsTheTotalWait()
    {
        string settingsPath = V1Fixtures.CopyTo(V1Fixtures.SettingsTruncated, _temp.File("settings.json"));
        var clock = new SteppedTimestampProvider();
        var waits = new List<TimeSpan>();

        var result = LegacySettingsReader.TryRead(settingsPath, maxAttempts: 10, Ms(50), retryBudget: Ms(400), delay =>
        {
            waits.Add(delay);
            clock.Advance(delay);
        }, clock);

        // 50 + 100 + 150 = 300 ms, the 4th wait is cut to the 100 ms left, then the budget stops the retries.
        Assert.Null(result);
        Assert.Equal([Ms(50), Ms(100), Ms(150), Ms(100)], waits);
    }

    [Fact]
    public void LegacySettingsReader_ExhaustedBudget_ReadsOnceWithoutWaiting()
    {
        string settingsPath = V1Fixtures.CopyTo(V1Fixtures.SettingsTruncated, _temp.File("settings.json"));
        var waits = new List<TimeSpan>();

        Assert.Null(LegacySettingsReader.TryRead(settingsPath, maxAttempts: 5, Ms(50), TimeSpan.Zero, waits.Add,
            new SteppedTimestampProvider()));
        Assert.Empty(waits);
    }

    [Fact]
    public void LegacyWriteInProgress_CompletedDuringRetries_MigrationKeepsTheV1Pair()
    {
        string settingsPath = _temp.File("settings.json");
        using var pending = LegacyExtensionSimulator.BeginSettingsWrite(settingsPath, "GBP", "JPY", writtenBytes: 20);
        Assert.True(Core.Helpers.AtomicFile.TryReadAllText(settingsPath, out var partial));
        Assert.False(LegacySettingsReader.TryParse(partial, out _));
        int waits = 0;

        // Deterministic: the old extension finishes its write during the first wait between two reads.
        var service = new PreferencesService(
            _temp.File("preferences.json"), settingsPath, new ManualTimeProvider(Now), new RegionInfo("JP"),
            readLegacySettings: path => LegacySettingsReader.TryRead(
                path, LegacySettingsReader.DefaultMaxAttempts, LegacySettingsReader.DefaultRetryDelay,
                LegacySettingsReader.DefaultRetryBudget, _ =>
                {
                    waits++;
                    pending.Complete();
                }));
        var prefs = service.Current;

        Assert.Equal(1, waits);
        Assert.Equal("GBP", prefs.SourceCurrency);
        Assert.Equal("JPY", prefs.Favorites[0]);
        Assert.Equal(V1Fixtures.Bytes(V1Fixtures.Settings), File.ReadAllBytes(settingsPath));
    }

    [Fact]
    public void LegacyWriteInterrupted_FileLeftTruncated_MigrationUsesRegionalDefaults()
    {
        string settingsPath = _temp.File("settings.json");
        // Process killed mid-write: the handle is closed, the file stays truncated.
        LegacyExtensionSimulator.BeginSettingsWrite(settingsPath, "GBP", "JPY", writtenBytes: 20).Dispose();

        var prefs = CreateService("GB").Current;

        Assert.Equal("GBP", prefs.SourceCurrency);
        Assert.Equal(["EUR", "USD", "CHF"], prefs.Favorites);
    }

    [Theory]
    [MemberData(nameof(V1Fixtures.UnreadableSettings), MemberType = typeof(V1Fixtures))]
    public void UnreadableSettings_Factory_UsesRegionalDefaults_FileUntouched(string fixture)
    {
        var paths = CoreServicesPaths.ForDataFolder(_temp.Path, demoMode: false);
        V1Fixtures.CopyTo(fixture, paths.LegacySettings);
        var expected = PreferencesMigrator.FromLegacy(null, WindowsRegion.Current());

        var services = CoreServicesFactory.Create(
            new CoreServicesOptions { TimeProvider = new ManualTimeProvider(Now) },
            paths,
            new FakeRateProvider(),
            new FakeHttpHandler().CreateClient(),
            isInternetAvailable: () => false);

        Assert.Equal(expected.SourceCurrency, services.Preferences.Current.SourceCurrency);
        Assert.Equal(expected.Favorites, services.Preferences.Current.Favorites);
        Assert.Equal(V1Fixtures.Bytes(fixture), File.ReadAllBytes(paths.LegacySettings));
    }

    private static TimeSpan Ms(int milliseconds) => TimeSpan.FromMilliseconds(milliseconds);

    /// <summary>Default attempts, delay and budget; waits recorded instead of slept, budget measured on a frozen clock.</summary>
    private static UserSettings? ReadCountingWaits(string path, List<TimeSpan> waits) =>
        LegacySettingsReader.TryRead(path, LegacySettingsReader.DefaultMaxAttempts, LegacySettingsReader.DefaultRetryDelay,
            LegacySettingsReader.DefaultRetryBudget, waits.Add, new SteppedTimestampProvider());

    /// <summary>
    /// Horloge du budget de <see cref="LegacySettingsReader"/> : horodatage figé, avancé à la main (ManualTimeProvider
    /// ne surcharge pas <see cref="TimeProvider.GetTimestamp"/>).
    /// </summary>
    private sealed class SteppedTimestampProvider : TimeProvider
    {
        private long _ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _ticks;

        public void Advance(TimeSpan delay) => _ticks += delay.Ticks;
    }
}
