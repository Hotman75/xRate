using xRate.Core.Alerts;
using xRate.Core.Hosting;
using xRate.Core.Services;
using xRate.Core.Settings;
using xRate.Core.Tests.Rates;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Hosting;

/// <summary>Phase 11 (PHASE11-EXT V14) : l'option BackUpCorruptPreferences arrive jusqu'au service des préférences.</summary>
[Collection(KnownCodesProviderCollection.Name)]
public sealed class CoreServicesFactoryBackupTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);

    private readonly Func<string, bool>? _previousProvider = CurrencyService.KnownCodesProvider;
    private readonly TempDirectory _temp = new();

    public void Dispose()
    {
        CurrencyService.KnownCodesProvider = _previousProvider;
        _temp.Dispose();
    }

    private CoreServices Create(CoreServicesOptions options) =>
        CoreServicesFactory.Create(
            options with { TimeProvider = new ManualTimeProvider(Now) },
            CoreServicesPaths.ForDataFolder(_temp.Path, demoMode: false),
            new FakeRateProvider(),
            new FakeHttpHandler().CreateClient(),
            isInternetAvailable: () => false);

    [Fact]
    public void Default_App_BacksUpAnUnreadableFile()
    {
        File.WriteAllText(_temp.File("preferences.json"), "{ oops");

        var services = Create(new CoreServicesOptions());
        _ = services.Preferences.Current;

        Assert.True(Assert.IsType<PreferencesService>(services.Preferences).BacksUpCorruptFile);
        Assert.True(File.Exists(_temp.File("preferences.json.bak")));
    }

    [Fact]
    public void Extension_NeverWritesTheBackup()
    {
        File.WriteAllText(_temp.File("preferences.json"), "{ oops");

        var services = Create(new CoreServicesOptions { BackUpCorruptPreferences = false });
        _ = services.Preferences.Current;

        Assert.False(Assert.IsType<PreferencesService>(services.Preferences).BacksUpCorruptFile);
        Assert.False(File.Exists(_temp.File("preferences.json.bak")));
    }

    [Fact]
    public async Task Default_App_MovesACorruptAlertsFileToTheBackup()
    {
        File.WriteAllText(_temp.File("alerts.json"), "{ oops");

        var services = Create(new CoreServicesOptions());
        var alerts = await services.Alerts.LoadAsync(CancellationToken.None);

        Assert.Empty(alerts);
        Assert.True(Assert.IsType<AlertStore>(services.Alerts).BacksUpCorruptFile);
        Assert.True(File.Exists(_temp.File("alerts.json.bak")));
        Assert.False(File.Exists(_temp.File("alerts.json")));
    }

    [Fact]
    public async Task Extension_NeverMovesACorruptAlertsFile()
    {
        File.WriteAllText(_temp.File("alerts.json"), "{ oops");

        var services = Create(new CoreServicesOptions { BackUpCorruptPreferences = false });
        var alerts = await services.Alerts.LoadAsync(CancellationToken.None);

        Assert.Empty(alerts);
        Assert.False(Assert.IsType<AlertStore>(services.Alerts).BacksUpCorruptFile);
        Assert.False(File.Exists(_temp.File("alerts.json.bak")));
        Assert.Equal("{ oops", File.ReadAllText(_temp.File("alerts.json")));
    }
}
