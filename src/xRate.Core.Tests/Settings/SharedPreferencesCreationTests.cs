using System.Text.Json.Nodes;
using xRate.Core.Settings;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Settings;

/// <summary>
/// Standalone extension: <see cref="SharedFavoritesEditor"/> and <see cref="SharedFeeEditor"/> built with initial
/// preferences create a <i>missing</i> preferences.json on the first edit that changes something, never replace an
/// existing file (unreadable or created meanwhile), and write nothing else. Always on a temporary folder.
/// </summary>
public sealed class SharedPreferencesCreationTests : IDisposable
{
    // Unique per test class: never contends with the real app or the other editor tests.
    private static readonly string LockName = @"Local\xRate.Tests.Creation." + Guid.NewGuid().ToString("N");
    private static readonly TimeSpan LockTimeout = TimeSpan.FromSeconds(2);

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private string PreferencesPath => _temp.File("preferences.json");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Initial preferences as the app builds them on a fresh install (region suggestions: two favorites).</summary>
    private static AppPreferences Initial() => new()
    {
        SourceCurrency = "EUR",
        Favorites = ["USD", "GBP"],
    };

    private SharedFavoritesEditor Favorites(Func<AppPreferences>? initial = null) =>
        new(PreferencesPath, LockName, LockTimeout, initial ?? Initial);

    private SharedFeeEditor Fees(Func<AppPreferences>? initial = null) =>
        new(PreferencesPath, LockName, LockTimeout, initial ?? Initial);

    private JsonObject ReadRoot() => (JsonObject)JsonNode.Parse(File.ReadAllText(PreferencesPath))!;

    private string[] ReadFavorites() => ReadRoot()["Favorites"]!.AsArray().Select(n => n!.GetValue<string>()).ToArray();

    private string[] FolderEntries() =>
        Directory.EnumerateFileSystemEntries(_temp.Path, "*", SearchOption.AllDirectories).Select(Path.GetFileName).ToArray()!;

    [Fact]
    public async Task Add_MissingFile_CreatesItFromInitialPreferencesPlusTheEdit()
    {
        Assert.Equal(SharedFavoriteEditResult.Added, await Favorites().AddAsync("jpy", Ct));

        Assert.Equal(["USD", "GBP", "JPY"], ReadFavorites());
        JsonObject root = ReadRoot();
        Assert.Equal(AppPreferences.CurrentSchemaVersion, root["SchemaVersion"]!.GetValue<int>());
        Assert.Equal("EUR", root["SourceCurrency"]!.GetValue<string>());
        // The app still shows its welcome dialog on its first launch.
        Assert.False(root["Onboarding"]!["Completed"]!.GetValue<bool>());
        // Only preferences.json: no settings.json, no .bak, no temporary file left.
        Assert.Equal(["preferences.json"], FolderEntries());
    }

    [Fact]
    public async Task CreatedFile_IsReadBackByTheAppDeserializer()
    {
        Assert.Equal(SharedFavoriteEditResult.Added, await Favorites().AddAsync("CHF", Ct));

        var service = new PreferencesService(PreferencesPath, _temp.File("settings.json"), TimeProvider.System, backUpCorruptFile: false);
        Assert.NotNull(service.ReadLatestStored());
        Assert.Equal(["USD", "GBP", "CHF"], service.Current.Favorites);
    }

    [Fact]
    public async Task Remove_And_Move_MissingFile_CreateIt()
    {
        Assert.Equal(SharedFavoriteEditResult.Removed, await Favorites().RemoveAsync("GBP", Ct));
        Assert.Equal(["USD"], ReadFavorites());

        File.Delete(PreferencesPath);
        Assert.Equal(SharedFavoriteEditResult.Moved, await Favorites().MoveAsync("GBP", -1, Ct));
        Assert.Equal(["GBP", "USD"], ReadFavorites());
    }

    [Fact]
    public async Task EditWithoutChange_MissingFile_CreatesNothing()
    {
        var editor = Favorites();

        Assert.Equal(SharedFavoriteEditResult.AlreadyPresent, await editor.AddAsync("USD", Ct));
        Assert.Equal(SharedFavoriteEditResult.IsSource, await editor.AddAsync("EUR", Ct));
        Assert.Equal(SharedFavoriteEditResult.NotPresent, await editor.RemoveAsync("JPY", Ct));
        Assert.Equal(SharedFavoriteEditResult.AtEdge, await editor.MoveAsync("USD", -1, Ct));
        Assert.Equal(SharedFavoriteEditResult.InvalidCode, await editor.AddAsync("??", Ct));
        Assert.Equal(SharedFeeEditResult.Unchanged, await Fees().SetAsync(FeePreset.None, 0, Ct));

        Assert.Empty(FolderEntries());
    }

    [Fact]
    public async Task Fee_MissingFile_CreatesItWithTheFee()
    {
        Assert.Equal(SharedFeeEditResult.Saved, await Fees().SetAsync(FeePreset.Bank, 0, Ct));

        JsonObject root = ReadRoot();
        var fees = (JsonObject)root["Fees"]!;
        Assert.True(fees["Enabled"]!.GetValue<bool>());
        Assert.Equal(2.5, fees["Percent"]!.GetValue<double>());
        Assert.Equal("Bank", fees["Preset"]!.GetValue<string>());
        Assert.Equal(["USD", "GBP"], ReadFavorites());
        Assert.Equal(["preferences.json"], FolderEntries());
    }

    [Fact]
    public async Task MissingFolder_IsCreated()
    {
        string path = Path.Combine(_temp.File("nested"), "preferences.json");
        var editor = new SharedFavoritesEditor(path, LockName, LockTimeout, Initial);

        Assert.Equal(SharedFavoriteEditResult.Added, await editor.AddAsync("JPY", Ct));

        Assert.True(File.Exists(path));
    }

    [Fact]
    public async Task CorruptFile_IsNeverReplaced_NorBackedUp()
    {
        const string corrupt = "{ \"SchemaVersion\": 2, \"Favorites\": [";
        File.WriteAllText(PreferencesPath, corrupt);

        Assert.Equal(SharedFavoriteEditResult.Unavailable, await Favorites().AddAsync("JPY", Ct));
        Assert.Equal(SharedFeeEditResult.Unavailable, await Fees().SetAsync(FeePreset.Bank, 0, Ct));

        Assert.Equal(corrupt, File.ReadAllText(PreferencesPath));
        Assert.Equal(["preferences.json"], FolderEntries());
    }

    [Fact]
    public async Task NewerSchema_IsNeverReplaced()
    {
        const string newer = """{ "SchemaVersion": 99, "SourceCurrency": "EUR", "Favorites": ["USD"] }""";
        File.WriteAllText(PreferencesPath, newer);

        Assert.Equal(SharedFavoriteEditResult.Unavailable, await Favorites().AddAsync("JPY", Ct));

        Assert.Equal(newer, File.ReadAllText(PreferencesPath));
    }

    [Fact]
    public async Task ExistingFile_IsEditedInPlace_InitialPreferencesUnused()
    {
        File.WriteAllText(PreferencesPath, """{ "SchemaVersion": 2, "SourceCurrency": "CHF", "Favorites": ["NOK"], "Theme": "Dark" }""");
        bool asked = false;

        Assert.Equal(SharedFavoriteEditResult.Added, await Favorites(() => { asked = true; return Initial(); }).AddAsync("JPY", Ct));

        Assert.False(asked);
        Assert.Equal(["NOK", "JPY"], ReadFavorites());
        Assert.Equal("Dark", ReadRoot()["Theme"]!.GetValue<string>());
    }

    [Fact]
    public async Task FileCreatedMeanwhileByTheApp_IsNotReplaced_TheEditGoesToIt()
    {
        // The "app" creates the file between the read (missing) and the creation of the editor.
        const string appFile = """{ "SchemaVersion": 2, "SourceCurrency": "CHF", "Favorites": ["NOK"], "Theme": "Dark", "AppOnly": 7 }""";
        AppPreferences RaceSeed()
        {
            File.WriteAllText(PreferencesPath, appFile);
            return Initial();
        }

        Assert.Equal(SharedFavoriteEditResult.Added, await Favorites(RaceSeed).AddAsync("JPY", Ct));

        JsonObject root = ReadRoot();
        Assert.Equal(["NOK", "JPY"], ReadFavorites());
        Assert.Equal("CHF", root["SourceCurrency"]!.GetValue<string>());
        Assert.Equal(7, root["AppOnly"]!.GetValue<int>());
    }

    [Fact]
    public async Task FeeFileCreatedMeanwhileByTheApp_IsNotReplaced_TheFeeGoesToIt()
    {
        const string appFile = """{ "SchemaVersion": 2, "SourceCurrency": "CHF", "Favorites": ["NOK"], "AppOnly": 7 }""";
        AppPreferences RaceSeed()
        {
            File.WriteAllText(PreferencesPath, appFile);
            return Initial();
        }

        Assert.Equal(SharedFeeEditResult.Saved, await Fees(RaceSeed).SetAsync(FeePreset.Visa, 0, Ct));

        JsonObject root = ReadRoot();
        Assert.Equal("Visa", root["Fees"]!["Preset"]!.GetValue<string>());
        Assert.Equal(["NOK"], ReadFavorites());
        Assert.Equal(7, root["AppOnly"]!.GetValue<int>());
    }

    [Fact]
    public async Task InitialPreferencesInstance_IsNeverModified()
    {
        AppPreferences initial = Initial();

        Assert.Equal(SharedFavoriteEditResult.Added, await Favorites(() => initial).AddAsync("JPY", Ct));

        Assert.Equal(["USD", "GBP"], initial.Favorites);
    }

    [Fact]
    public async Task ConcurrentFirstEdits_BothLand_InOneFile()
    {
        var favorites = Favorites();
        var fees = Fees();

        var results = await Task.WhenAll(
            favorites.AddAsync("JPY", Ct),
            fees.SetAsync(FeePreset.Bank, 0, Ct).ContinueWith(t => t.Result == SharedFeeEditResult.Saved
                ? SharedFavoriteEditResult.Added : SharedFavoriteEditResult.Unavailable, Ct, TaskContinuationOptions.None, TaskScheduler.Default));

        Assert.All(results, r => Assert.Equal(SharedFavoriteEditResult.Added, r));
        Assert.Equal(["USD", "GBP", "JPY"], ReadFavorites());
        Assert.Equal("Bank", ReadRoot()["Fees"]!["Preset"]!.GetValue<string>());
    }
}
