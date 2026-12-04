using xRate.Core.Alerts;
using xRate.Core.Conversions;
using xRate.Core.History;
using xRate.Core.Hosting;
using xRate.Core.Services;
using xRate.Core.Tests.Rates;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Hosting;

/// <summary>
/// Phase 9 : profil de démo et <c>--samples</c> branchés par la fabrique, sans aucune écriture
/// (ni fichier réel, ni alerts.json / conversions.json, même dans le dossier demo).
/// </summary>
[Collection(KnownCodesProviderCollection.Name)]
public sealed class DemoProfileSessionTests : IDisposable
{
    private readonly Func<string, bool>? _previousProvider = CurrencyService.KnownCodesProvider;
    private readonly TempDirectory _temp = new();

    public void Dispose()
    {
        CurrencyService.KnownCodesProvider = _previousProvider;
        _temp.Dispose();
    }

    private CoreServices CreateDemo(DemoProfile? profile) =>
        CoreServicesFactory.Create(
            new CoreServicesOptions { DemoMode = true, DemoProfile = profile },
            CoreServicesPaths.ForDataFolder(_temp.Path, demoMode: true),
            catalogHttpClient: new FakeHttpHandler().CreateClient());

    private static DemoProfile Japanese(bool samples) =>
        DemoProfile.Create("JPY", 100000, ["USD", "EUR", "CNY", "KRW", "XAU"], "EUR", HistoryRange.Year, samples);

    [Fact]
    public async Task NoProfile_BehaviorUnchanged()
    {
        var services = CreateDemo(profile: null);

        var p = services.Preferences.Current;
        Assert.Equal("EUR", p.SourceCurrency);
        Assert.Equal(["USD", "GBP", "JPY", "CHF", "XAU"], p.Favorites);
        Assert.Equal("USD", p.SelectedFavorite);
        Assert.Equal("1250", p.LastAmountText);
        Assert.Equal(HistoryRange.Month, p.ChartRange);
        Assert.IsType<AlertStore>(services.Alerts);
        Assert.Empty(await services.Alerts.LoadAsync(TestContext.Current.CancellationToken));
        Assert.Empty(services.ConversionHistory.Items);
    }

    [Fact]
    public void Profile_SeedsThePreferences()
    {
        var p = CreateDemo(Japanese(samples: false)).Preferences.Current;

        Assert.Equal("JPY", p.SourceCurrency);
        Assert.Equal("100000", p.LastAmountText);
        Assert.Equal(["USD", "EUR", "CNY", "KRW", "XAU"], p.Favorites);
        Assert.Equal("EUR", p.SelectedFavorite);
        Assert.Equal(HistoryRange.Year, p.ChartRange);
    }

    [Fact]
    public async Task Profile_WithoutSamples_HasNoSampleData()
    {
        var services = CreateDemo(Japanese(samples: false));

        Assert.IsType<AlertStore>(services.Alerts);
        Assert.Empty(await services.Alerts.LoadAsync(TestContext.Current.CancellationToken));
        Assert.Empty(services.ConversionHistory.Items);
    }

    [Fact]
    public async Task Profile_IgnoredOutsideDemo()
    {
        File.WriteAllText(_temp.File("preferences.json"), """{"SchemaVersion":2,"SourceCurrency":"GBP","Favorites":["CAD"]}""");

        var services = CoreServicesFactory.Create(
            new CoreServicesOptions { DemoProfile = Japanese(samples: true) },
            CoreServicesPaths.ForDataFolder(_temp.Path, demoMode: false),
            new FakeRateProvider(),
            new FakeHttpHandler().CreateClient(),
            () => false);

        Assert.False(services.IsDemo);
        Assert.Equal("GBP", services.Preferences.Current.SourceCurrency);
        Assert.IsType<AlertStore>(services.Alerts);
        Assert.Empty(await services.Alerts.LoadAsync(TestContext.Current.CancellationToken));
        Assert.Empty(services.ConversionHistory.Items);
    }

    [Fact]
    public async Task Samples_LoadAlertsAndHistory_InMemory()
    {
        var profile = Japanese(samples: true);
        var services = CreateDemo(profile);
        var ct = TestContext.Current.CancellationToken;

        Assert.Equal(DemoSampleData.CreateAlerts(profile), await services.Alerts.LoadAsync(ct));
        Assert.Equal(DemoSampleData.CreateConversions(profile), services.ConversionHistory.Items);
        Assert.Equal(DemoSampleData.CreateAlerts(profile), await services.AlertManager.ListAsync(ct));
    }

    [Fact]
    public async Task Samples_EditsAndChecks_WriteNoFile()
    {
        File.WriteAllText(_temp.File("alerts.json"), """{"alerts":[]}""");
        File.WriteAllText(_temp.File("preferences.json"), """{"SchemaVersion":2}""");
        var before = Snapshot();
        var ct = TestContext.Current.CancellationToken;

        var services = CreateDemo(Japanese(samples: true));
        await services.Rates.ForceRefreshAsync(ct);
        var alerts = await services.Alerts.LoadAsync(ct);
        await services.AlertManager.DeleteAsync(alerts[0].Id, ct);
        await services.AlertChecker.CheckAsync(ct);
        await services.CacheAlertChecker.CheckWithRatesAsync(ct);
        await services.ConversionHistory.AddAsync(
            new ConversionRecord(DateTimeOffset.UtcNow, "5", "JPY", "USD", 5, 0.03, 0.006, null, null, ConversionOrigin.Board), ct);
        await services.ConversionHistory.ClearAsync(ct);

        Assert.Equal(alerts.Count - 1, (await services.Alerts.LoadAsync(ct)).Count);
        Assert.Equal(before, Snapshot());
        string demo = Path.Combine(_temp.Path, CoreServicesPaths.DemoFolderName);
        Assert.False(File.Exists(Path.Combine(demo, "alerts.json")));
        Assert.False(File.Exists(Path.Combine(demo, "conversions.json")));
        Assert.False(File.Exists(Path.Combine(demo, "preferences.json")));
    }

    [Fact]
    public async Task Samples_NextSession_StartsFromSamplesAgain()
    {
        var ct = TestContext.Current.CancellationToken;
        var first = CreateDemo(Japanese(samples: true));
        foreach (var alert in await first.Alerts.LoadAsync(ct)) await first.AlertManager.DeleteAsync(alert.Id, ct);

        var second = CreateDemo(Japanese(samples: true));

        Assert.Equal(4, (await second.Alerts.LoadAsync(ct)).Count);
    }

    /// <summary>Tous les fichiers du dossier de données, dossier demo compris.</summary>
    private Dictionary<string, string> Snapshot() =>
        Directory.GetFiles(_temp.Path, "*", SearchOption.AllDirectories).ToDictionary(f => f, File.ReadAllText);
}
