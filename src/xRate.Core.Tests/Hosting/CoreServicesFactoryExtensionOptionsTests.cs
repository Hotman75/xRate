using xRate.Core.Hosting;
using xRate.Core.Services;
using xRate.Core.Settings;
using xRate.Core.Tests.Rates;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Hosting;

/// <summary>
/// <see cref="CoreServicesOptions.CommandPaletteExtension"/> (the exact options of the extension process) really enables
/// the creation of a missing preferences.json on the first edit: the option is set, and the factory honors it (a
/// wrapped preferences service would silently drop the initial preferences, hence the creation).
/// </summary>
[Collection(KnownCodesProviderCollection.Name)]
public sealed class CoreServicesFactoryExtensionOptionsTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    private readonly Func<string, bool>? _previousProvider = CurrencyService.KnownCodesProvider;
    private readonly TempDirectory _temp = new();
    private readonly List<CoreServices> _created = [];

    public void Dispose()
    {
        CurrencyService.KnownCodesProvider = _previousProvider;
        foreach (var services in _created) (services.Preferences as IDisposable)?.Dispose();
        _temp.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private CoreServices Create(CoreServicesOptions options)
    {
        var services = CoreServicesFactory.Create(
            options with { TimeProvider = new ManualTimeProvider(Now) },
            CoreServicesPaths.ForDataFolder(_temp.Path, options.DemoMode),
            new FakeRateProvider(),
            new FakeHttpHandler().CreateClient(),
            isInternetAvailable: () => false);
        _created.Add(services);
        return services;
    }

    [Fact]
    public void ExtensionOptions_EnableTheCreation_AndNeverBackUp()
    {
        Assert.True(CoreServicesOptions.CommandPaletteExtension.CreatePreferencesOnFirstEdit);
        Assert.False(CoreServicesOptions.CommandPaletteExtension.BackUpCorruptPreferences);
        Assert.False(CoreServicesOptions.CommandPaletteExtension.DemoMode);
    }

    [Fact]
    public void ExtensionOptions_FactoryHonorsTheCreation()
    {
        var services = Create(CoreServicesOptions.CommandPaletteExtension);

        Assert.True(services.CreatesPreferencesOnFirstEdit);
        Assert.IsType<PreferencesService>(services.Preferences);
    }

    [Fact]
    public async Task ExtensionOptions_FirstEdit_CreatesPreferencesJson()
    {
        var services = Create(CoreServicesOptions.CommandPaletteExtension);
        Assert.False(File.Exists(_temp.File("preferences.json")));

        Assert.Equal(SharedFeeEditResult.Saved, await services.SharedFees.SetAsync(FeePreset.Bank, 0, Ct));

        Assert.True(File.Exists(_temp.File("preferences.json")));
    }

    [Fact]
    public void AppOptions_DoNotCreate()
    {
        Assert.False(Create(new CoreServicesOptions()).CreatesPreferencesOnFirstEdit);
    }

    [Fact]
    public void DemoMode_DoesNotCreate()
    {
        Assert.False(Create(CoreServicesOptions.CommandPaletteExtension with { DemoMode = true }).CreatesPreferencesOnFirstEdit);
    }
}
