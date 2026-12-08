using System.Text.Json.Nodes;
using xRate.Core.Settings;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Settings;

/// <summary><see cref="SharedCopyFormatEditor"/>: CopyDecimalSeparator field only, file never created. Temporary folder.</summary>
public sealed class SharedCopyFormatEditorTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private string PreferencesPath => _temp.File("preferences.json");

    private SharedCopyFormatEditor CreateEditor() => new(PreferencesPath);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private void WritePreferences(string extra = "") =>
        File.WriteAllText(PreferencesPath, $$"""
            {
              "SchemaVersion": 2,
              "SourceCurrency": "EUR",
              "Favorites": ["USD"],
              "Theme": "Dark"{{extra}}
            }
            """);

    private JsonObject ReadRoot() => (JsonObject)JsonNode.Parse(File.ReadAllText(PreferencesPath))!;

    [Fact]
    public async Task MissingFile_IsUnavailable_AndNeverCreated()
    {
        Assert.Equal(SharedCopyFormatEditResult.Unavailable, await CreateEditor().SetDecimalSeparatorAsync(CopyDecimalSeparator.Comma, Ct));

        Assert.False(File.Exists(PreferencesPath));
    }

    [Fact]
    public async Task Comma_WritesTheFieldByName_AndKeepsTheOthers()
    {
        WritePreferences(""", "FutureField": { "x": 1 }""");

        Assert.Equal(SharedCopyFormatEditResult.Saved, await CreateEditor().SetDecimalSeparatorAsync(CopyDecimalSeparator.Comma, Ct));

        JsonObject root = ReadRoot();
        Assert.Equal("Comma", root["CopyDecimalSeparator"]!.GetValue<string>());
        Assert.Equal(1, root["FutureField"]!["x"]!.GetValue<int>());
        Assert.Equal("Dark", root["Theme"]!.GetValue<string>());
        Assert.Equal(["USD"], root["Favorites"]!.AsArray().Select(n => n!.GetValue<string>()));
    }

    [Fact]
    public async Task SameValue_IsUnchanged_AndFileUntouched()
    {
        WritePreferences(""", "CopyDecimalSeparator": "Period" """);
        string before = File.ReadAllText(PreferencesPath);

        Assert.Equal(SharedCopyFormatEditResult.Unchanged, await CreateEditor().SetDecimalSeparatorAsync(CopyDecimalSeparator.Period, Ct));

        Assert.Equal(before, File.ReadAllText(PreferencesPath));
    }

    [Fact]
    public async Task MissingField_ReadsAsAutomatic_SoAutomaticIsUnchanged()
    {
        WritePreferences();
        string before = File.ReadAllText(PreferencesPath);

        Assert.Equal(SharedCopyFormatEditResult.Unchanged, await CreateEditor().SetDecimalSeparatorAsync(CopyDecimalSeparator.Automatic, Ct));

        Assert.Equal(before, File.ReadAllText(PreferencesPath));
    }

    [Fact]
    public async Task UnknownValue_IsRefused_AndFileUntouched()
    {
        WritePreferences();
        string before = File.ReadAllText(PreferencesPath);

        Assert.Equal(SharedCopyFormatEditResult.Invalid, await CreateEditor().SetDecimalSeparatorAsync((CopyDecimalSeparator)42, Ct));

        Assert.Equal(before, File.ReadAllText(PreferencesPath));
    }

    [Fact]
    public async Task CorruptedFile_IsUnavailable_NeverRewritten()
    {
        File.WriteAllText(PreferencesPath, "{ not json");

        Assert.Equal(SharedCopyFormatEditResult.Unavailable, await CreateEditor().SetDecimalSeparatorAsync(CopyDecimalSeparator.Comma, Ct));

        Assert.Equal("{ not json", File.ReadAllText(PreferencesPath));
    }
}
