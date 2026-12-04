using xRate.Core.Hosting;

namespace xRate.Core.Tests.Hosting;

public class CoreServicesPathsTests
{
    private static readonly string Root = Path.Combine(Path.GetTempPath(), "xrate-paths");

    [Fact]
    public void ForDataFolder_RealMode_MatchesPathHelperLayout()
    {
        var paths = CoreServicesPaths.ForDataFolder(Root, demoMode: false);

        Assert.Equal(Path.Combine(Root, "rates_all.json"), paths.RatesCache);
        Assert.Equal(Path.Combine(Root, "currencies.json"), paths.Currencies);
        Assert.Equal(Path.Combine(Root, "preferences.json"), paths.Preferences);
        Assert.Equal(Path.Combine(Root, "settings.json"), paths.LegacySettings);
        Assert.Equal(Path.Combine(Root, "history"), paths.HistoryDirectory);
        Assert.Equal(Path.Combine(Root, "alerts.json"), paths.Alerts);
    }

    [Fact]
    public void ForDataFolder_DemoMode_IsolatesWritableFiles()
    {
        var demo = Path.Combine(Root, CoreServicesPaths.DemoFolderName);

        var paths = CoreServicesPaths.ForDataFolder(Root, demoMode: true);

        Assert.Equal(Path.Combine(Root, "rates_all.json"), paths.RatesCache);
        Assert.Equal(Path.Combine(Root, "currencies.json"), paths.Currencies);
        Assert.Equal(Path.Combine(Root, "settings.json"), paths.LegacySettings);
        Assert.Equal(Path.Combine(demo, "preferences.json"), paths.Preferences);
        Assert.Equal(Path.Combine(demo, "history"), paths.HistoryDirectory);
        Assert.Equal(Path.Combine(demo, "alerts.json"), paths.Alerts);
    }

    [Fact]
    public void ForDataFolder_EmptyFolder_Throws()
    {
        Assert.Throws<ArgumentException>(() => CoreServicesPaths.ForDataFolder("", demoMode: false));
    }
}
