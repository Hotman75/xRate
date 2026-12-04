using xRate.Core.Hosting;
using xRate.Core.Rates;
using xRate.Core.Services;
using xRate.Core.Tests.Rates;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Hosting;

[Collection(KnownCodesProviderCollection.Name)]
public sealed class CoreServicesFactoryTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 10, 0, 0, TimeSpan.Zero);

    private readonly Func<string, bool>? _previousProvider = CurrencyService.KnownCodesProvider;
    private readonly TempDirectory _temp = new();

    public void Dispose()
    {
        CurrencyService.KnownCodesProvider = _previousProvider;
        _temp.Dispose();
    }

    private CoreServices CreateOffline(FakeRateProvider? provider = null) =>
        CoreServicesFactory.Create(
            new CoreServicesOptions { TimeProvider = new ManualTimeProvider(Now) },
            CoreServicesPaths.ForDataFolder(_temp.Path, demoMode: false),
            provider ?? new FakeRateProvider(),
            new FakeHttpHandler().CreateClient(),
            isInternetAvailable: () => false);

    [Fact]
    public void Create_WiresCatalogBeforeFirstPreferencesRead()
    {
        // "ZZZZ" n'existe que dans le catalogue : la migration de settings.json v1 ne le garde
        // que si KnownCodesProvider est branché avant la première lecture des préférences.
        File.WriteAllText(_temp.File("currencies.json"), """
            {"fetchedAtUtc":"2026-11-29T10:00:00+00:00","currencies":[
              {"iso_code":"EUR","name":"Euro","symbol":"€","type":"currency"},
              {"iso_code":"USD","name":"US Dollar","symbol":"$","type":"currency"},
              {"iso_code":"ZZZZ","name":"Test coin","symbol":null,"type":"crypto"}]}
            """);
        File.WriteAllText(_temp.File("settings.json"), """{"DefaultFrom":"ZZZZ","DefaultTo":"USD"}""");

        var services = CreateOffline();

        Assert.True(CurrencyService.IsValidCurrencyCode("ZZZZ"));
        Assert.True(services.Catalog.TryGet("ZZZZ", out _));
        Assert.Equal("ZZZZ", services.Preferences.Current.SourceCurrency);
    }

    [Fact]
    public void Create_LeavesLegacySettingsUntouched()
    {
        const string legacy = """{"DefaultFrom":"EUR","DefaultTo":"JPY"}""";
        File.WriteAllText(_temp.File("settings.json"), legacy);

        var services = CreateOffline();

        Assert.Equal("EUR", services.Preferences.Current.SourceCurrency);
        Assert.Equal(legacy, File.ReadAllText(_temp.File("settings.json")));
    }

    [Fact]
    public void Create_ExposesSharedClockAndRealMode()
    {
        var clock = new ManualTimeProvider(Now);

        var services = CoreServicesFactory.Create(
            new CoreServicesOptions { TimeProvider = clock },
            CoreServicesPaths.ForDataFolder(_temp.Path, demoMode: false),
            new FakeRateProvider(),
            new FakeHttpHandler().CreateClient(),
            () => false);

        Assert.Same(clock, services.Time);
        Assert.False(services.IsDemo);
        Assert.IsAssignableFrom<IRatesService>(services.Rates);
        Assert.NotNull(services.History);
        Assert.NotNull(services.Alerts);
        Assert.NotNull(services.AlertChecker);
    }

    [Fact]
    public async Task Create_ExposesPhase6Services_CacheCheckerNeverCallsTheProvider()
    {
        var provider = new FakeRateProvider();
        var services = CreateOffline(provider);
        var ct = TestContext.Current.CancellationToken;

        Assert.NotNull(services.AlertManager);
        Assert.NotNull(services.CacheAlertChecker);
        Assert.NotNull(services.WidgetComposer);

        var added = await services.AlertManager.AddAsync(
            new Core.Alerts.AlertDraft("EUR", "USD", Core.Alerts.AlertDirection.Above, 1.10, false), 1.0, ct);
        Assert.Equal(Core.Alerts.AlertValidationError.None, added.Error);
        Assert.Single(await services.Alerts.LoadAsync(ct));

        Assert.Empty(await services.CacheAlertChecker.CheckWithRatesAsync(ct));
        Assert.Empty(provider.Calls);

        string json = await services.WidgetComposer.ComposeJsonAsync(Core.Widgets.WidgetSize.Small, false, ct);
        Assert.Contains("\"refreshText\":\"Refresh\"", json);
    }

    [Fact]
    public async Task Create_DemoMode_UsesFrozenRatesAndNeverWritesTheRatesCache()
    {
        var paths = CoreServicesPaths.ForDataFolder(_temp.Path, demoMode: true);

        var services = CoreServicesFactory.Create(new CoreServicesOptions { DemoMode = true }, paths);
        await services.Rates.ForceRefreshAsync(TestContext.Current.CancellationToken);

        Assert.True(services.IsDemo);
        Assert.Same(DemoRateProvider.Clock, services.Time);
        var rates = services.Rates.GetCachedRates("EUR", ["USD"]);
        Assert.Equal(1.0969, rates["USD"], 4);
        Assert.False(File.Exists(paths.RatesCache));
    }

    [Fact]
    public async Task Create_DemoMode_IgnoresANewerRealRatesCache()
    {
        // Real cache synced after the frozen demo date: it must not hide the demo rates nor their dates
        // (footer "Rates from 29/11 · synced 2 min ago" on reproducible screenshots).
        var paths = CoreServicesPaths.ForDataFolder(_temp.Path, demoMode: true);
        const string realCache = """{ "LastUpdate": "2026-12-01T09:00:00Z", "RatesDate": "2026-12-01", "Rates": { "EUR": 1, "USD": 1.2 }, "Source": "Frankfurter" }""";
        File.WriteAllText(paths.RatesCache, realCache);

        var services = CoreServicesFactory.Create(new CoreServicesOptions { DemoMode = true }, paths);
        await services.Rates.ForceRefreshAsync(TestContext.Current.CancellationToken);

        Assert.Equal(DemoRateProvider.RatesDate, services.Rates.RatesDate);
        Assert.Equal(DemoRateProvider.FetchedAtUtc, services.Rates.LastSyncUtc);
        Assert.Equal(1.0969, services.Rates.GetCachedRates("EUR", ["USD"])["USD"], 4);
        Assert.Equal(realCache, File.ReadAllText(paths.RatesCache));
    }

    [Fact]
    public async Task Create_RatesServiceUsesInjectedProvider()
    {
        var provider = new FakeRateProvider
        {
            Latest = (b, _) => FakeRateProvider.Snapshot(b.Value, RateSourceNames.Frankfurter, new DateOnly(2026, 11, 27), ("USD", 1.1))
        };
        var services = CoreServicesFactory.Create(
            new CoreServicesOptions { TimeProvider = new ManualTimeProvider(Now) },
            CoreServicesPaths.ForDataFolder(_temp.Path, demoMode: false),
            provider,
            new FakeHttpHandler().CreateClient(),
            () => true);

        await services.Rates.ForceRefreshAsync(TestContext.Current.CancellationToken);

        Assert.NotEmpty(provider.Calls);
        Assert.Equal(1.1, services.Rates.GetCachedRates("EUR", ["USD"])["USD"], 4);
    }

    [Fact]
    public async Task FetchRatesAsync_SkipsInvalidQuotesAndReturnsProviderRates()
    {
        var provider = new FakeRateProvider
        {
            Latest = (b, q) => FakeRateProvider.Snapshot(b.Value, RateSourceNames.Frankfurter, null,
                [.. q!.Select(c => (c.Value, 2.0))])
        };

        var rates = await CoreServicesFactory.FetchRatesAsync(provider, "EUR", ["USD", "not a code"], TestContext.Current.CancellationToken);

        Assert.NotNull(rates);
        Assert.Equal(["USD"], rates.Keys);
        var call = Assert.Single(provider.Calls);
        Assert.Equal("EUR", call.Base.Value);
    }

    [Fact]
    public async Task FetchRatesAsync_InvalidBaseOrNoValidQuote_ReturnsNullWithoutCall()
    {
        var provider = new FakeRateProvider();
        var ct = TestContext.Current.CancellationToken;

        Assert.Null(await CoreServicesFactory.FetchRatesAsync(provider, "", ["USD"], ct));
        Assert.Null(await CoreServicesFactory.FetchRatesAsync(provider, "EUR", ["?"], ct));
        Assert.Empty(provider.Calls);
    }

    [Fact]
    public void Create_NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => CoreServicesFactory.Create(null!));
        Assert.Throws<ArgumentNullException>(() => CoreServicesFactory.Create(new CoreServicesOptions(), null!));
    }
}
