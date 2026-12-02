using System.Globalization;
using xRate.Core.Text;
using xRate.Presentation.Text.Resources;

namespace xRate.Presentation.Tests.Text.Resources;

public class ResourceSyncTextsTests
{
    private static readonly CultureInfo EnUs = CultureInfo.GetCultureInfo("en-US");

    [Fact]
    public void EnglishResw_RendersExactlyEnglishSyncTexts()
    {
        var source = ReswStringSource.FromAppResw("en-US");
        var texts = new ResourceSyncTexts(source, culture: () => EnUs);

        Assert.Equal(SyncTextsExercise.CallAll(EnglishSyncTexts.Instance), SyncTextsExercise.CallAll(texts));
        Assert.Empty(source.Missing);
    }

    [Fact]
    public void AppAndExtensionResw_ShareSyncValues()
    {
        string root = ReswStringSource.FindRepoRoot();
        var app = ReswStringSource.Load(Path.Combine(root, "src", "xRate.App", "Strings", "en-US", "Resources.resw"));
        var ext = ReswStringSource.Load(Path.Combine(root, "src", "xRateExt", "Strings", "en-US", "Resources.resw"));

        foreach (var (key, value) in ext.Where(e => e.Key.StartsWith("Sync", StringComparison.Ordinal)))
        {
            Assert.True(app.TryGetValue(key, out var appValue), key);
            Assert.Equal(value, appValue);
        }
    }

    [Fact]
    public void FrenchSource_UsesTemplates()
    {
        var source = new ReswStringSource(new Dictionary<string, string>
        {
            ["SyncMinutesAgo"] = "il y a {0} min",
            ["SyncSynced"] = "synchronisé {0}",
            ["SyncSyncedCapitalized"] = "Synchronisé {0}",
        }, "fr-FR");
        var texts = new ResourceSyncTexts(source, culture: () => CultureInfo.GetCultureInfo("fr-FR"));

        Assert.Equal("il y a 5 min", texts.MinutesAgo(5));
        Assert.Equal("synchronisé à l’instant", texts.Synced("à l’instant", false));
        Assert.Equal("Synchronisé à l’instant", texts.Synced("à l’instant", true));
        Assert.Equal("3 h ago", texts.HoursAgo(3));
        Assert.Equal("Offline", texts.Offline);
    }

    [Fact]
    public void MissingKeys_UseGivenFallback()
    {
        var fallback = new ResourceSyncTexts(
            new ReswStringSource(new Dictionary<string, string> { ["SyncOffline"] = "Hors ligne" }, "fr-FR"));
        var texts = new ResourceSyncTexts(new ReswStringSource(new Dictionary<string, string>(), "fr-FR"), fallback);

        Assert.Equal("Hors ligne", texts.Offline);
        Assert.Equal("Syncing…", texts.Syncing);
    }
}
