using System.Text.Json.Nodes;
using xRate.Core.Settings;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Settings;

/// <summary><see cref="SharedFeeEditor"/> (Lot E, E9) : nœud Fees seul, fichier jamais créé. Toujours sur un dossier temporaire.</summary>
public sealed class SharedFeeEditorTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private string PreferencesPath => _temp.File("preferences.json");

    private SharedFeeEditor CreateEditor() => new(PreferencesPath);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private void WritePreferences(string fees = "", string extra = "") =>
        File.WriteAllText(PreferencesPath, $$"""
            {
              "SchemaVersion": 2,
              "SourceCurrency": "EUR",
              "Favorites": ["USD"],
              "Theme": "Dark"{{fees}}{{extra}}
            }
            """);

    private JsonObject ReadRoot() => (JsonObject)JsonNode.Parse(File.ReadAllText(PreferencesPath))!;

    [Fact]
    public async Task MissingFile_IsUnavailable_AndNeverCreated()
    {
        Assert.Equal(SharedFeeEditResult.Unavailable, await CreateEditor().SetAsync(FeePreset.Bank, 0, Ct));

        Assert.False(File.Exists(PreferencesPath));
        Assert.Empty(Directory.EnumerateFileSystemEntries(_temp.Path));
    }

    [Fact]
    public async Task Bank_WritesFeesNode_AndKeepsUnknownFields()
    {
        WritePreferences(extra: """, "FutureField": { "x": 1 }""");

        Assert.Equal(SharedFeeEditResult.Saved, await CreateEditor().SetAsync(FeePreset.Bank, 0, Ct));

        JsonObject root = ReadRoot();
        var fees = (JsonObject)root["Fees"]!;
        Assert.True(fees["Enabled"]!.GetValue<bool>());
        Assert.Equal(2.5, fees["Percent"]!.GetValue<double>());
        Assert.Equal("Bank", fees["Preset"]!.GetValue<string>());
        Assert.Equal(1, root["FutureField"]!["x"]!.GetValue<int>());
        Assert.Equal("Dark", root["Theme"]!.GetValue<string>());
        Assert.Equal(["USD"], root["Favorites"]!.AsArray().Select(n => n!.GetValue<string>()));
    }

    [Fact]
    public async Task Custom_KeepsUnknownSubfieldsOfFees()
    {
        WritePreferences(fees: """, "Fees": { "Enabled": false, "Percent": 0, "Preset": "None", "Note": "kept" }""");

        Assert.Equal(SharedFeeEditResult.Saved, await CreateEditor().SetAsync(FeePreset.Custom, 1.75, Ct));

        var fees = (JsonObject)ReadRoot()["Fees"]!;
        Assert.Equal(1.75, fees["Percent"]!.GetValue<double>());
        Assert.Equal("Custom", fees["Preset"]!.GetValue<string>());
        Assert.Equal("kept", fees["Note"]!.GetValue<string>());
    }

    [Fact]
    public async Task SameFee_IsUnchanged_AndFileUntouched()
    {
        WritePreferences(fees: """, "Fees": { "Enabled": true, "Percent": 2.5, "Preset": "Bank" }""");
        string before = File.ReadAllText(PreferencesPath);

        Assert.Equal(SharedFeeEditResult.Unchanged, await CreateEditor().SetAsync(FeePreset.Bank, 0, Ct));

        Assert.Equal(before, File.ReadAllText(PreferencesPath));
    }

    [Theory]
    [InlineData(25.01)]
    [InlineData(-30)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public async Task InvalidCustomPercent_IsRefused_AndFileUntouched(double percent)
    {
        WritePreferences();
        string before = File.ReadAllText(PreferencesPath);

        Assert.Equal(SharedFeeEditResult.InvalidPercent, await CreateEditor().SetAsync(FeePreset.Custom, percent, Ct));

        Assert.Equal(before, File.ReadAllText(PreferencesPath));
    }

    [Fact]
    public async Task CorruptedFile_IsUnavailable_NeverRewrittenNorBackedUp()
    {
        File.WriteAllText(PreferencesPath, "{ not json");

        Assert.Equal(SharedFeeEditResult.Unavailable, await CreateEditor().SetAsync(FeePreset.Bank, 0, Ct));

        Assert.Equal("{ not json", File.ReadAllText(PreferencesPath));
        Assert.Single(Directory.EnumerateFileSystemEntries(_temp.Path));
    }
}
