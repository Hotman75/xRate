using System.Text.Json.Nodes;
using xRate.Core.Settings;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Settings;

/// <summary><see cref="SharedFavoritesEditor"/> (phase 7, T4). Toujours sur un dossier temporaire.</summary>
public sealed class SharedFavoritesEditorTests : IDisposable
{
    private static readonly string[] TwelveCodes =
        ["USD", "GBP", "JPY", "CHF", "CAD", "AUD", "SEK", "NOK", "DKK", "PLN", "CZK", "HUF"];

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private string PreferencesPath => _temp.File("preferences.json");

    private SharedFavoritesEditor CreateEditor() => new(PreferencesPath);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private void WritePreferences(string source, IEnumerable<string> favorites, string? selected = null, string extra = "")
    {
        string list = string.Join(", ", favorites.Select(f => $"\"{f}\""));
        string selectedJson = selected is null ? "null" : $"\"{selected}\"";
        File.WriteAllText(PreferencesPath, $$"""
            {
              "SchemaVersion": 2,
              "SourceCurrency": "{{source}}",
              "Favorites": [{{list}}],
              "SelectedFavorite": {{selectedJson}},
              "LastAmountText": "100",
              "Theme": "Dark"{{extra}}
            }
            """);
    }

    private JsonObject ReadRoot() => (JsonObject)JsonNode.Parse(File.ReadAllText(PreferencesPath))!;

    private string[] ReadFavorites() => ReadRoot()["Favorites"]!.AsArray().Select(n => n!.GetValue<string>()).ToArray();

    private string? ReadSelected() => ReadRoot()["SelectedFavorite"]?.GetValue<string>();

    [Fact]
    public async Task MissingFile_IsUnavailable_AndNeverCreated()
    {
        var editor = CreateEditor();

        Assert.Equal(SharedFavoriteEditResult.Unavailable, await editor.AddAsync("USD", Ct));
        Assert.Equal(SharedFavoriteEditResult.Unavailable, await editor.RemoveAsync("USD", Ct));

        Assert.False(File.Exists(PreferencesPath));
        Assert.Empty(Directory.EnumerateFileSystemEntries(_temp.Path));
    }

    [Fact]
    public async Task MissingFolder_IsUnavailable_AndNothingCreated()
    {
        string folder = _temp.File("missing");
        var editor = new SharedFavoritesEditor(Path.Combine(folder, "preferences.json"));

        Assert.Equal(SharedFavoriteEditResult.Unavailable, await editor.AddAsync("USD", Ct));
        Assert.False(Directory.Exists(folder));
    }

    [Fact]
    public async Task Add_AppendsNormalizedCode()
    {
        WritePreferences("EUR", ["USD"], "USD");

        Assert.Equal(SharedFavoriteEditResult.Added, await CreateEditor().AddAsync(" gbp ", Ct));

        Assert.Equal(["USD", "GBP"], ReadFavorites());
        Assert.Equal("USD", ReadSelected());
    }

    [Fact]
    public async Task Remove_RemovesCode_CaseInsensitive()
    {
        WritePreferences("EUR", ["USD", "GBP", "JPY"], "USD");

        Assert.Equal(SharedFavoriteEditResult.Removed, await CreateEditor().RemoveAsync("gbp", Ct));

        Assert.Equal(["USD", "JPY"], ReadFavorites());
        Assert.Equal("USD", ReadSelected());
    }

    [Fact]
    public async Task Remove_NotPresent_LeavesFileUntouched()
    {
        WritePreferences("EUR", ["USD"], "USD");
        string before = File.ReadAllText(PreferencesPath);

        Assert.Equal(SharedFavoriteEditResult.NotPresent, await CreateEditor().RemoveAsync("JPY", Ct));
        Assert.Equal(before, File.ReadAllText(PreferencesPath));
    }

    [Fact]
    public async Task Add_ThirteenthFavorite_IsRefused()
    {
        WritePreferences("EUR", TwelveCodes, "USD");
        string before = File.ReadAllText(PreferencesPath);

        Assert.Equal(SharedFavoriteEditResult.LimitReached, await CreateEditor().AddAsync("INR", Ct));
        Assert.Equal(before, File.ReadAllText(PreferencesPath));
    }

    [Fact]
    public async Task Add_TwelfthFavorite_IsAccepted()
    {
        WritePreferences("EUR", TwelveCodes[..11], "USD");

        Assert.Equal(SharedFavoriteEditResult.Added, await CreateEditor().AddAsync("HUF", Ct));
        Assert.Equal(AppPreferences.MaxFavorites, ReadFavorites().Length);
    }

    [Fact]
    public async Task Add_Source_IsRefused()
    {
        WritePreferences("EUR", ["USD"], "USD");
        string before = File.ReadAllText(PreferencesPath);

        Assert.Equal(SharedFavoriteEditResult.IsSource, await CreateEditor().AddAsync("eur", Ct));
        Assert.Equal(before, File.ReadAllText(PreferencesPath));
    }

    [Fact]
    public async Task Add_Duplicate_IsRefused()
    {
        WritePreferences("EUR", ["USD", "GBP"], "USD");
        string before = File.ReadAllText(PreferencesPath);

        Assert.Equal(SharedFavoriteEditResult.AlreadyPresent, await CreateEditor().AddAsync("gbp", Ct));
        Assert.Equal(before, File.ReadAllText(PreferencesPath));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("12")]
    [InlineData("XQZ")]
    public async Task Add_InvalidCode_IsRefused(string? code)
    {
        WritePreferences("EUR", ["USD"], "USD");
        string before = File.ReadAllText(PreferencesPath);

        Assert.Equal(SharedFavoriteEditResult.InvalidCode, await CreateEditor().AddAsync(code, Ct));
        Assert.Equal(before, File.ReadAllText(PreferencesPath));
    }

    [Fact]
    public async Task SchemaVersion3_IsUnavailable_AndLeftIntact()
    {
        const string newer = """{ "SchemaVersion": 3, "SourceCurrency": "EUR", "Favorites": ["USD"], "Future": { "x": 1 } }""";
        File.WriteAllText(PreferencesPath, newer);
        var editor = CreateEditor();

        Assert.Equal(SharedFavoriteEditResult.Unavailable, await editor.AddAsync("GBP", Ct));
        Assert.Equal(SharedFavoriteEditResult.Unavailable, await editor.RemoveAsync("USD", Ct));
        Assert.Equal(newer, File.ReadAllText(PreferencesPath));
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("")]
    [InlineData("[1, 2, 3]")]
    [InlineData("""{ "SchemaVersion": "two", "Favorites": ["USD"] }""")]
    [InlineData("""{ "SchemaVersion": 2, "Favorites": "USD" }""")]
    public async Task CorruptFile_IsUnavailable_AndLeftIntact(string content)
    {
        File.WriteAllText(PreferencesPath, content);
        var editor = CreateEditor();

        Assert.Equal(SharedFavoriteEditResult.Unavailable, await editor.AddAsync("GBP", Ct));
        Assert.Equal(SharedFavoriteEditResult.Unavailable, await editor.RemoveAsync("USD", Ct));
        Assert.Equal(content, File.ReadAllText(PreferencesPath));
        Assert.False(File.Exists(PreferencesPath + ".bak"));
    }

    [Fact]
    public async Task UnknownAndOtherFields_AreKept()
    {
        WritePreferences("EUR", ["USD"], "USD", extra: """
            ,
              "FutureFlag": true,
              "FutureObject": { "Nested": [1, 2, { "Deep": "value" }] },
              "Compact": { "RowCount": 5, "HotkeyKey": 67, "UnknownCompact": 42 }
            """);
        var before = ReadRoot();

        Assert.Equal(SharedFavoriteEditResult.Added, await CreateEditor().AddAsync("JPY", Ct));

        var after = ReadRoot();
        Assert.Equal(["USD", "JPY"], ReadFavorites());
        foreach (var (name, node) in before)
        {
            if (name is "Favorites") continue;
            Assert.True(JsonNode.DeepEquals(node, after[name]), $"Field {name} changed.");
        }
        Assert.Equal(before.Count, after.Count);
        Assert.Equal(42, after["Compact"]!["UnknownCompact"]!.GetValue<int>());
        Assert.Equal("value", after["FutureObject"]!["Nested"]![2]!["Deep"]!.GetValue<string>());
    }

    [Fact]
    public async Task EditedFile_IsReadByTheApp()
    {
        WritePreferences("EUR", ["USD"], "USD", extra: """
            ,
              "FutureFlag": true
            """);

        Assert.Equal(SharedFavoriteEditResult.Added, await CreateEditor().AddAsync("CHF", Ct));

        var service = new PreferencesService(PreferencesPath, _temp.File("settings.json"), TimeProvider.System, new System.Globalization.RegionInfo("FR"));
        var current = service.Current;
        Assert.Equal(["USD", "CHF"], current.Favorites);
        Assert.Equal(AppTheme.Dark, current.Theme);
        Assert.Equal("100", current.LastAmountText);
        Assert.False(File.Exists(PreferencesPath + ".bak"));
    }

    [Fact]
    public async Task RemoveSelected_SelectsFirstRemaining_LikeTheApp()
    {
        WritePreferences("EUR", ["USD", "GBP", "JPY"], "GBP");

        Assert.Equal(SharedFavoriteEditResult.Removed, await CreateEditor().RemoveAsync("GBP", Ct));

        // Même règle que FavoritesManager.Remove : la sélection disparue revient à la première favorite.
        var expected = new AppPreferences { SourceCurrency = "EUR", Favorites = ["USD", "GBP", "JPY"], SelectedFavorite = "GBP" };
        new FavoritesManager(expected).Remove("GBP");

        Assert.Equal(expected.Favorites, ReadFavorites());
        Assert.Equal(expected.SelectedFavorite, ReadSelected());
        Assert.Equal("USD", ReadSelected());
    }

    [Fact]
    public async Task RemoveLastFavorite_ClearsSelection()
    {
        WritePreferences("EUR", ["USD"], "USD");

        Assert.Equal(SharedFavoriteEditResult.Removed, await CreateEditor().RemoveAsync("USD", Ct));

        Assert.Empty(ReadFavorites());
        Assert.True(ReadRoot().ContainsKey("SelectedFavorite"));
        Assert.Null(ReadSelected());
    }

    [Fact]
    public async Task FileWithoutFavoritesNode_AddCreatesTheNodeOnly()
    {
        File.WriteAllText(PreferencesPath, """{ "SchemaVersion": 2, "SourceCurrency": "EUR", "Other": 1 }""");

        Assert.Equal(SharedFavoriteEditResult.Added, await CreateEditor().AddAsync("USD", Ct));

        var root = ReadRoot();
        Assert.Equal(["USD"], ReadFavorites());
        Assert.False(root.ContainsKey("SelectedFavorite"));
        Assert.Equal(1, root["Other"]!.GetValue<int>());
        Assert.Equal("EUR", root["SourceCurrency"]!.GetValue<string>());
    }

    [Fact]
    public async Task ConcurrentAdds_AreAllKept()
    {
        WritePreferences("EUR", [], null);
        var editor = CreateEditor();
        string[] codes = ["USD", "GBP", "JPY", "CHF", "CAD", "AUD"];

        var results = await Task.WhenAll(codes.Select(c => Task.Run(() => editor.AddAsync(c, Ct), Ct)));

        Assert.All(results, r => Assert.Equal(SharedFavoriteEditResult.Added, r));
        Assert.Equal(codes.Order(), ReadFavorites().Order());
    }

    [Fact]
    public async Task NoTemporaryFileLeftBehind()
    {
        WritePreferences("EUR", ["USD"], "USD");

        await CreateEditor().AddAsync("GBP", Ct);

        Assert.Equal(["preferences.json"], Directory.EnumerateFiles(_temp.Path).Select(Path.GetFileName));
    }
}
