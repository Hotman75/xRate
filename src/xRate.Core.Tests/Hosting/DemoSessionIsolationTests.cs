using xRate.Core.Hosting;
using xRate.Core.Services;
using xRate.Core.Tests.Rates;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Hosting;

/// <summary>Une session démo est déterministe et ne modifie aucun fichier réel de l'utilisateur.</summary>
[Collection(KnownCodesProviderCollection.Name)]
public sealed class DemoSessionIsolationTests : IDisposable
{
    private const string RealSettings = """{"DefaultFrom":"JPY","DefaultTo":"BRL"}""";
    private const string RealPreferences = """{"SchemaVersion":2,"SourceCurrency":"JPY","Favorites":["BRL"]}""";
    private const string RealRates = """{"not":"touched"}""";
    private const string RealCurrencies = """
        {"fetchedAtUtc":"2020-01-01T00:00:00+00:00","currencies":[
          {"iso_code":"EUR","name":"Euro","symbol":"€","type":"currency"}]}
        """;

    private readonly Func<string, bool>? _previousProvider = CurrencyService.KnownCodesProvider;
    private readonly TempDirectory _temp = new();

    public void Dispose()
    {
        CurrencyService.KnownCodesProvider = _previousProvider;
        _temp.Dispose();
    }

    private CoreServices CreateDemo(bool showsWelcome = false) =>
        CoreServicesFactory.Create(
            new CoreServicesOptions { DemoMode = true, DemoShowsWelcome = showsWelcome },
            CoreServicesPaths.ForDataFolder(_temp.Path, demoMode: true),
            catalogHttpClient: new FakeHttpHandler().CreateClient());

    private void WriteRealFiles()
    {
        File.WriteAllText(_temp.File("settings.json"), RealSettings);
        File.WriteAllText(_temp.File("preferences.json"), RealPreferences);
        File.WriteAllText(_temp.File("rates_all.json"), RealRates);
        File.WriteAllText(_temp.File("currencies.json"), RealCurrencies);
    }

    [Fact]
    public void DemoPreferences_ComeFromSeed_NotFromRealFiles()
    {
        WriteRealFiles();

        var services = CreateDemo();

        var p = services.Preferences.Current;
        Assert.Equal(DemoPreferencesSeed.SourceCurrency, p.SourceCurrency);
        Assert.Equal(DemoPreferencesSeed.Favorites, p.Favorites);
        Assert.True(p.Onboarding.Completed);
        Assert.Null(p.Rating.PromptedUtc);
    }

    [Fact]
    public void DemoShowsWelcome_LeavesOnboardingPending()
    {
        Assert.False(CreateDemo(showsWelcome: true).Preferences.Current.Onboarding.Completed);
    }

    [Fact]
    public void DemoShowsWelcome_IgnoredOutsideDemo()
    {
        File.WriteAllText(_temp.File("preferences.json"), """{"SchemaVersion":2,"Onboarding":{"Completed":true}}""");

        var services = CoreServicesFactory.Create(
            new CoreServicesOptions { DemoShowsWelcome = true },
            CoreServicesPaths.ForDataFolder(_temp.Path, demoMode: false),
            new FakeRateProvider(),
            new FakeHttpHandler().CreateClient(),
            () => false);

        Assert.False(services.IsDemo);
        Assert.True(services.Preferences.Current.Onboarding.Completed);
    }

    [Fact]
    public void DemoCatalog_IsFrozenBuiltInList()
    {
        WriteRealFiles(); // cache réel ne contenant que EUR : ignoré en démo

        var services = CreateDemo();

        Assert.True(services.Catalog.IsFrozen);
        Assert.False(services.Catalog.IsFromApi);
        foreach (var code in DemoPreferencesSeed.Favorites) Assert.True(services.Catalog.TryGet(code, out _), code);
        Assert.Equal(services.Catalog.All.Select(c => c.Code.Value), CreateDemo().Catalog.All.Select(c => c.Code.Value));
    }

    [Fact]
    public async Task DemoSession_WritesNoRealFile()
    {
        WriteRealFiles();
        var before = SnapshotFiles();
        var ct = TestContext.Current.CancellationToken;

        var services = CreateDemo();
        await services.Rates.ForceRefreshAsync(ct);
        await services.Catalog.RefreshAsync(ct);
        var p = services.Preferences.Current;
        p.SourceCurrency = "USD";
        p.Favorites = ["CAD"];
        p.Onboarding.Completed = true;
        p.Rating.ConversionCount = 42;
        await services.Preferences.SaveAsync(p, ct);

        Assert.Equal("USD", services.Preferences.Current.SourceCurrency);
        Assert.Equal(before, SnapshotFiles());
        Assert.False(File.Exists(Path.Combine(_temp.Path, CoreServicesPaths.DemoFolderName, "preferences.json")));
    }

    [Fact]
    public async Task DemoSession_PricesAllSeededFavorites()
    {
        var services = CreateDemo();
        await services.Rates.ForceRefreshAsync(TestContext.Current.CancellationToken);

        var rates = services.Rates.GetCachedRates(DemoPreferencesSeed.SourceCurrency, [.. DemoPreferencesSeed.Favorites]);

        Assert.All(DemoPreferencesSeed.Favorites, code => Assert.True(rates.ContainsKey(code), code));
    }

    [Fact]
    public async Task NextDemoSession_StartsFromSeedAgain()
    {
        var first = CreateDemo();
        var p = first.Preferences.Current;
        p.SourceCurrency = "USD";
        await first.Preferences.SaveAsync(p, TestContext.Current.CancellationToken);

        var second = CreateDemo();

        Assert.Equal(DemoPreferencesSeed.SourceCurrency, second.Preferences.Current.SourceCurrency);
    }

    private Dictionary<string, string> SnapshotFiles() =>
        Directory.GetFiles(_temp.Path, "*", SearchOption.AllDirectories)
            .Where(f => !f.Contains(Path.DirectorySeparatorChar + CoreServicesPaths.DemoFolderName + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            .ToDictionary(f => f, File.ReadAllText);
}
