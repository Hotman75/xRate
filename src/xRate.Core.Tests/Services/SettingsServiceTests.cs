using xRate.Core.Services;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Services;

public class SettingsServiceTests
{
    private static UserSettings LoadFrom(TempDirectory temp, string json)
    {
        string path = temp.File("settings.json");
        File.WriteAllText(path, json);
        return new SettingsService(path).GetSettings(forceReload: true);
    }

    [Fact]
    public void UnknownCodes_FallBackToEurAndUsd()
    {
        using var temp = new TempDirectory();

        var settings = LoadFrom(temp, """{ "DefaultFrom": "ZZZ", "DefaultTo": "../evil" }""");

        Assert.Equal("EUR", settings.DefaultFrom);
        Assert.Equal("USD", settings.DefaultTo);
    }

    [Fact]
    public void NullCodes_FallBackToDefaults()
    {
        using var temp = new TempDirectory();

        var settings = LoadFrom(temp, """{ "DefaultFrom": null, "DefaultTo": null }""");

        Assert.Equal("EUR", settings.DefaultFrom);
        Assert.Equal("USD", settings.DefaultTo);
    }

    [Fact]
    public void KnownCodes_AreNormalizedAndKept()
    {
        using var temp = new TempDirectory();

        var settings = LoadFrom(temp, """{ "DefaultFrom": " gbp ", "DefaultTo": "JPY" }""");

        Assert.Equal("GBP", settings.DefaultFrom);
        Assert.Equal("JPY", settings.DefaultTo);
    }

    [Fact]
    public void OnlyInvalidCodeIsReplaced()
    {
        using var temp = new TempDirectory();

        var settings = LoadFrom(temp, """{ "DefaultFrom": "CHF", "DefaultTo": "NOPE" }""");

        Assert.Equal("CHF", settings.DefaultFrom);
        Assert.Equal("USD", settings.DefaultTo);
    }

    [Fact]
    public void CorruptJson_ReturnsDefaults()
    {
        using var temp = new TempDirectory();

        var settings = LoadFrom(temp, "{ not json");

        Assert.Equal("EUR", settings.DefaultFrom);
        Assert.Equal("USD", settings.DefaultTo);
    }

    [Fact]
    public void MissingFile_ReturnsDefaults()
    {
        using var temp = new TempDirectory();

        var settings = new SettingsService(temp.File("settings.json")).GetSettings(forceReload: true);

        Assert.Equal("EUR", settings.DefaultFrom);
        Assert.Equal("USD", settings.DefaultTo);
    }

    [Fact]
    public async Task SavedSettings_AreReloaded()
    {
        using var temp = new TempDirectory();
        string path = temp.File("settings.json");

        await new SettingsService(path).SaveSettingsAsync(new UserSettings { DefaultFrom = "CAD", DefaultTo = "BRL" });
        var reloaded = new SettingsService(path).GetSettings(forceReload: true);

        Assert.Equal("CAD", reloaded.DefaultFrom);
        Assert.Equal("BRL", reloaded.DefaultTo);
    }

    [Fact]
    public async Task SaveSettingsAsync_ReturnsTrue_AndKeepsTheTwoFieldV1Format()
    {
        using var temp = new TempDirectory();
        string path = temp.File("settings.json");

        bool saved = await new SettingsService(path).SaveSettingsAsync(new UserSettings { DefaultFrom = "GBP", DefaultTo = "JPY" });

        Assert.True(saved);
        using var document = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path));
        var names = document.RootElement.EnumerateObject().Select(p => p.Name).ToArray();
        Assert.Equal(["DefaultFrom", "DefaultTo"], names);
    }

    [Fact]
    public async Task SaveSettingsAsync_CreatesTheMissingParentFolder()
    {
        using var temp = new TempDirectory();
        string path = Path.Combine(temp.Path, "missing", "settings.json");

        bool saved = await new SettingsService(path).SaveSettingsAsync(new UserSettings { DefaultFrom = "CHF", DefaultTo = "CAD" });

        Assert.True(saved);
        Assert.Equal("CHF", new SettingsService(path).GetSettings(forceReload: true).DefaultFrom);
    }

    [Fact]
    public async Task SaveSettingsAsync_ReturnsFalse_WhenTheFileCannotBeReplaced()
    {
        using var temp = new TempDirectory();
        // A folder where the file should be: AtomicFile cannot replace it (no exception reaches the caller).
        string path = temp.File("settings.json");
        Directory.CreateDirectory(path);

        bool saved = await new SettingsService(path).SaveSettingsAsync(new UserSettings { DefaultFrom = "CHF", DefaultTo = "CAD" });

        Assert.False(saved);
    }

    [Fact]
    public void SourceGeneratedContext_SerializesIndentedWithExistingPropertyNames()
    {
        // Génération de source (compatible PublishTrimmed) : même format que l'ancien fichier.
        string json = System.Text.Json.JsonSerializer.Serialize(
            new UserSettings { DefaultFrom = "CHF", DefaultTo = "JPY" },
            SettingsJsonContext.Default.UserSettings);

        Assert.Contains("\"DefaultFrom\": \"CHF\"", json);
        Assert.Contains("\"DefaultTo\": \"JPY\"", json);
        Assert.Contains('\n', json);

        var roundTrip = System.Text.Json.JsonSerializer.Deserialize(json, SettingsJsonContext.Default.UserSettings);
        Assert.Equal("CHF", roundTrip!.DefaultFrom);
        Assert.Equal("JPY", roundTrip.DefaultTo);
    }

    [Fact]
    public void SourceGeneratedContext_HasMetadataWithoutReflection()
    {
        Assert.NotNull(SettingsJsonContext.Default.UserSettings);
        Assert.NotNull(SettingsJsonContext.Default.UserSettings.Properties);
    }
}
