using xRate.Core.Hosting;
using xRate.Core.Services;
using xRate.Core.Tests.TestUtilities;
using xRate.Core.Text;
using xRate.Core.Widgets;

namespace xRate.Core.Tests.Hosting;

/// <summary>Phase 8: <see cref="CoreServicesOptions.WidgetTexts"/> reaches the widget composer.</summary>
[Collection(KnownCodesProviderCollection.Name)]
public sealed class CoreServicesFactoryWidgetTextsTests : IDisposable
{
    private readonly Func<string, bool>? _previousProvider = CurrencyService.KnownCodesProvider;
    private readonly TempDirectory _temp = new();

    public void Dispose()
    {
        CurrencyService.KnownCodesProvider = _previousProvider;
        _temp.Dispose();
    }

    [Fact]
    public async Task Create_DemoWithWidgetTexts_CardUsesThem()
    {
        var texts = new WidgetTexts("vaut", "Ajoutez des favoris", "Actualiser", EnglishSyncTexts.Instance);
        var services = CoreServicesFactory.Create(
            new CoreServicesOptions { DemoMode = true, WidgetTexts = texts },
            CoreServicesPaths.ForDataFolder(_temp.Path, demoMode: true));

        string json = await services.WidgetComposer.ComposeJsonAsync(WidgetSize.Small, false, TestContext.Current.CancellationToken);

        Assert.Contains("\"refreshText\":\"Actualiser\"", json, StringComparison.Ordinal);
        Assert.Contains("\"equalsText\":\"vaut\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Create_DemoWithoutWidgetTexts_CardIsEnglish()
    {
        var services = CoreServicesFactory.Create(
            new CoreServicesOptions { DemoMode = true },
            CoreServicesPaths.ForDataFolder(_temp.Path, demoMode: true));

        string json = await services.WidgetComposer.ComposeJsonAsync(WidgetSize.Small, false, TestContext.Current.CancellationToken);

        Assert.Contains("\"refreshText\":\"Refresh\"", json, StringComparison.Ordinal);
    }
}
