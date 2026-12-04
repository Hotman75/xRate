using xRate.Core.Backup;
using xRate.Core.Conversions;
using xRate.Core.History;
using xRate.Core.Hosting;
using xRate.Core.Services;
using xRate.Core.Tests.Rates;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Hosting;

/// <summary>Phase 7b, lot A : vraies implémentations branchées par la fabrique.</summary>
[Collection(KnownCodesProviderCollection.Name)]
public sealed class CoreServicesFactoryPhase7bTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    private readonly Func<string, bool>? _previousProvider = CurrencyService.KnownCodesProvider;
    private readonly TempDirectory _temp = new();

    public void Dispose()
    {
        CurrencyService.KnownCodesProvider = _previousProvider;
        _temp.Dispose();
    }

    private CoreServices Create(bool demo) =>
        CoreServicesFactory.Create(
            new CoreServicesOptions { TimeProvider = new ManualTimeProvider(Now), DemoMode = demo },
            CoreServicesPaths.ForDataFolder(_temp.Path, demoMode: demo),
            new FakeRateProvider(),
            new FakeHttpHandler().CreateClient(),
            isInternetAvailable: () => false);

    [Fact]
    public void RealMode_UsesThePhase7bServices()
    {
        var services = Create(demo: false);

        Assert.IsType<HistoricalRateService>(services.HistoricalRates);
        Assert.IsType<HistoryRangeService>(services.HistoryRange);
        Assert.IsType<ConversionHistoryStore>(services.ConversionHistory);
        Assert.IsType<SettingsBackup>(services.Backup);
    }

    [Fact]
    public async Task RealMode_ConversionHistory_IsNextToPreferences()
    {
        var services = Create(demo: false);
        var record = new ConversionRecord(Now, "100 usd", "USD", "EUR", 100, 92, 0.92, null, null, ConversionOrigin.Board);

        Assert.True(await services.ConversionHistory.AddAsync(record, TestContext.Current.CancellationToken));

        var paths = CoreServicesPaths.ForDataFolder(_temp.Path, demoMode: false);
        string expected = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(paths.Preferences))!, "conversions.json");
        Assert.Equal(expected, CoreServicesFactory.ConversionsPath(paths));
        Assert.True(File.Exists(expected));
    }

    [Fact]
    public async Task DemoMode_ConversionHistory_StaysInMemory()
    {
        var services = Create(demo: true);
        var record = new ConversionRecord(Now, "100 usd", "USD", "EUR", 100, 92, 0.92, null, null, ConversionOrigin.Board);

        Assert.IsType<InMemoryConversionHistory>(services.ConversionHistory);
        await services.ConversionHistory.AddAsync(record, TestContext.Current.CancellationToken);
        Assert.Empty(Directory.GetFiles(_temp.Path, "conversions.json", SearchOption.AllDirectories));
    }
}
