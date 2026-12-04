using System.Text.Json.Nodes;
using xRate.Core.Settings;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Settings;

/// <summary><see cref="SharedFavoritesEditor.SetDefaultPairAsync"/>: source, then first favorite; always on a temporary folder.</summary>
public sealed class SharedFavoritesEditorDefaultPairTests : IDisposable
{
    private static readonly string[] TwelveCodes =
        ["USD", "GBP", "JPY", "CHF", "CAD", "AUD", "SEK", "NOK", "DKK", "PLN", "CZK", "HUF"];

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private string PreferencesPath => _temp.File("preferences.json");

    private SharedFavoritesEditor CreateEditor() => new(PreferencesPath);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private void WritePreferences(string source, IEnumerable<string> favorites, string? selected = null, string? compare = null)
    {
        string list = string.Join(", ", favorites.Select(f => $"\"{f}\""));
        string selectedJson = selected is null ? "null" : $"\"{selected}\"";
        string compareJson = compare is null ? string.Empty : $", \"CompareSelection\": {compare}";
        File.WriteAllText(PreferencesPath, $$"""
            {
              "SchemaVersion": 2,
              "SourceCurrency": "{{source}}",
              "Favorites": [{{list}}],
              "SelectedFavorite": {{selectedJson}},
              "Theme": "Dark",
              "FutureField": { "Kept": true }{{compareJson}}
            }
            """);
    }

    private JsonObject ReadRoot() => (JsonObject)JsonNode.Parse(File.ReadAllText(PreferencesPath))!;

    private string ReadSource() => ReadRoot()["SourceCurrency"]!.GetValue<string>();

    private string[] ReadFavorites() => ReadRoot()["Favorites"]!.AsArray().Select(n => n!.GetValue<string>()).ToArray();

    private string? ReadSelected() => ReadRoot()["SelectedFavorite"]?.GetValue<string>();

    [Fact]
    public async Task MissingFile_IsUnavailable_AndNeverCreated()
    {
        Assert.Equal(SharedFavoriteEditResult.Unavailable, await CreateEditor().SetDefaultPairAsync("EUR", "USD", Ct));
        Assert.False(File.Exists(PreferencesPath));
    }

    [Fact]
    public async Task InvalidCode_FileUntouched()
    {
        WritePreferences("EUR", ["USD"]);
        string before = File.ReadAllText(PreferencesPath);

        Assert.Equal(SharedFavoriteEditResult.InvalidCode, await CreateEditor().SetDefaultPairAsync("EUR", "1A", Ct));
        Assert.Equal(SharedFavoriteEditResult.InvalidCode, await CreateEditor().SetDefaultPairAsync(null, "USD", Ct));
        Assert.Equal(before, File.ReadAllText(PreferencesPath));
    }

    [Fact]
    public async Task ExistingFavorite_MovedFirst_SourceUnchanged_OtherFieldsKept()
    {
        WritePreferences("EUR", ["USD", "GBP", "JPY"], "GBP");

        Assert.Equal(SharedFavoriteEditResult.DefaultPairSet, await CreateEditor().SetDefaultPairAsync("eur", "jpy", Ct));

        Assert.Equal("EUR", ReadSource());
        Assert.Equal(["JPY", "USD", "GBP"], ReadFavorites());
        Assert.Equal("GBP", ReadSelected());
        Assert.Equal("Dark", ReadRoot()["Theme"]!.GetValue<string>());
        Assert.True(ReadRoot()["FutureField"]!["Kept"]!.GetValue<bool>());
    }

    [Fact]
    public async Task NewTarget_AddedFirst()
    {
        WritePreferences("EUR", ["USD", "GBP"]);

        Assert.Equal(SharedFavoriteEditResult.DefaultPairSet, await CreateEditor().SetDefaultPairAsync("EUR", "CHF", Ct));

        Assert.Equal(["CHF", "USD", "GBP"], ReadFavorites());
    }

    [Fact]
    public async Task NewSource_WasFavorite_SwappedWithOldSource()
    {
        WritePreferences("EUR", ["USD", "GBP", "JPY"], "GBP");

        Assert.Equal(SharedFavoriteEditResult.DefaultPairSet, await CreateEditor().SetDefaultPairAsync("GBP", "JPY", Ct));

        Assert.Equal("GBP", ReadSource());
        // GBP left the favorites for EUR (swap in place, selection follows), then JPY moved first.
        Assert.Equal(["JPY", "USD", "EUR"], ReadFavorites());
        Assert.Equal("EUR", ReadSelected());
    }

    [Fact]
    public async Task TargetIsOldSource_SwapThenFirst()
    {
        WritePreferences("EUR", ["USD", "GBP"]);

        Assert.Equal(SharedFavoriteEditResult.DefaultPairSet, await CreateEditor().SetDefaultPairAsync("USD", "EUR", Ct));

        Assert.Equal("USD", ReadSource());
        Assert.Equal(["EUR", "GBP"], ReadFavorites());
    }

    [Fact]
    public async Task SameCodeTwice_OnlySourceChanges()
    {
        WritePreferences("EUR", ["USD", "GBP"]);

        Assert.Equal(SharedFavoriteEditResult.DefaultPairSet, await CreateEditor().SetDefaultPairAsync("CHF", "CHF", Ct));

        Assert.Equal("CHF", ReadSource());
        Assert.Equal(["USD", "GBP"], ReadFavorites());
    }

    [Fact]
    public async Task AlreadyDefault_FileNotRewritten()
    {
        WritePreferences("EUR", ["USD", "GBP"]);
        string before = File.ReadAllText(PreferencesPath);

        Assert.Equal(SharedFavoriteEditResult.DefaultPairSet, await CreateEditor().SetDefaultPairAsync("EUR", "USD", Ct));

        Assert.Equal(before, File.ReadAllText(PreferencesPath));
    }

    [Fact]
    public async Task FavoritesFull_NewTarget_NothingWritten_SourceNeither()
    {
        WritePreferences("EUR", TwelveCodes);
        string before = File.ReadAllText(PreferencesPath);

        Assert.Equal(SharedFavoriteEditResult.LimitReached, await CreateEditor().SetDefaultPairAsync("USD", "MXN", Ct));

        Assert.Equal(before, File.ReadAllText(PreferencesPath));
    }

    [Fact]
    public async Task FavoritesFull_ExistingTarget_Moved()
    {
        WritePreferences("EUR", TwelveCodes);

        Assert.Equal(SharedFavoriteEditResult.DefaultPairSet, await CreateEditor().SetDefaultPairAsync("EUR", "HUF", Ct));

        Assert.Equal("HUF", ReadFavorites()[0]);
        Assert.Equal(12, ReadFavorites().Length);
    }

    [Fact]
    public async Task ResolverReadsTheEditedPair()
    {
        WritePreferences("GBP", ["JPY", "USD"]);

        await CreateEditor().SetDefaultPairAsync("EUR", "USD", Ct);

        var prefs = new AppPreferences { SourceCurrency = ReadSource(), Favorites = [.. ReadFavorites()] };
        var pair = DefaultPairResolver.Resolve(prefs, null, RegionDefaults.For("FR"));
        Assert.Equal(("EUR", "USD"), (pair.Source.Value, pair.Target.Value));
    }

    [Fact]
    public async Task NewSource_InCompareSelection_ReplacedByOldSource()
    {
        WritePreferences("EUR", ["USD", "GBP", "JPY"], "USD", compare: """["GBP", "USD"]""");

        Assert.Equal(SharedFavoriteEditResult.DefaultPairSet, await CreateEditor().SetDefaultPairAsync("GBP", "JPY", Ct));

        Assert.Equal(["EUR", "USD"], ReadRoot()["CompareSelection"]!.AsArray().Select(n => n!.GetValue<string>()));
    }

    [Fact]
    public async Task CompareSelectionUnaffected_NodeLeftAsIs()
    {
        WritePreferences("EUR", ["USD", "GBP", "JPY"], "USD", compare: "null");

        Assert.Equal(SharedFavoriteEditResult.DefaultPairSet, await CreateEditor().SetDefaultPairAsync("GBP", "JPY", Ct));

        Assert.Null(ReadRoot()["CompareSelection"]);
    }
}
