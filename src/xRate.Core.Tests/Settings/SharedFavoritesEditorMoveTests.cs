using System.Text.Json.Nodes;
using xRate.Core.Settings;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Settings;

/// <summary><see cref="SharedFavoritesEditor.MoveAsync"/> (Lot E, E6). Toujours sur un dossier temporaire.</summary>
public sealed class SharedFavoritesEditorMoveTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private string PreferencesPath => _temp.File("preferences.json");

    private SharedFavoritesEditor CreateEditor() => new(PreferencesPath);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private void WritePreferences() =>
        File.WriteAllText(PreferencesPath, """
            {
              "SchemaVersion": 2,
              "SourceCurrency": "EUR",
              "Favorites": ["USD", "GBP", "JPY"],
              "SelectedFavorite": "GBP",
              "Theme": "Dark",
              "FutureField": 42
            }
            """);

    private JsonObject ReadRoot() => (JsonObject)JsonNode.Parse(File.ReadAllText(PreferencesPath))!;

    private string[] ReadFavorites() => ReadRoot()["Favorites"]!.AsArray().Select(n => n!.GetValue<string>()).ToArray();

    [Fact]
    public async Task MissingFile_IsUnavailable_AndNeverCreated()
    {
        Assert.Equal(SharedFavoriteEditResult.Unavailable, await CreateEditor().MoveAsync("USD", 1, Ct));
        Assert.False(File.Exists(PreferencesPath));
    }

    [Fact]
    public async Task MoveDown_SwapsWithNext_AndKeepsOtherFields()
    {
        WritePreferences();

        Assert.Equal(SharedFavoriteEditResult.Moved, await CreateEditor().MoveAsync("usd", 1, Ct));

        Assert.Equal(["GBP", "USD", "JPY"], ReadFavorites());
        JsonObject root = ReadRoot();
        Assert.Equal("GBP", root["SelectedFavorite"]!.GetValue<string>());
        Assert.Equal(42, root["FutureField"]!.GetValue<int>());
    }

    [Fact]
    public async Task MoveUp_SwapsWithPrevious()
    {
        WritePreferences();

        Assert.Equal(SharedFavoriteEditResult.Moved, await CreateEditor().MoveAsync("JPY", -1, Ct));

        Assert.Equal(["USD", "JPY", "GBP"], ReadFavorites());
    }

    [Theory]
    [InlineData("USD", -1)]
    [InlineData("JPY", 1)]
    [InlineData("GBP", 0)]
    public async Task AtEdge_LeavesFileUntouched(string code, int offset)
    {
        WritePreferences();
        string before = File.ReadAllText(PreferencesPath);

        Assert.Equal(SharedFavoriteEditResult.AtEdge, await CreateEditor().MoveAsync(code, offset, Ct));

        Assert.Equal(before, File.ReadAllText(PreferencesPath));
    }

    [Fact]
    public async Task UnknownFavorite_IsNotPresent()
    {
        WritePreferences();

        Assert.Equal(SharedFavoriteEditResult.NotPresent, await CreateEditor().MoveAsync("CHF", 1, Ct));
        Assert.Equal(SharedFavoriteEditResult.InvalidCode, await CreateEditor().MoveAsync("not a code", 1, Ct));
    }
}
