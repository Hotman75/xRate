using System.Text.Json.Nodes;
using xRate.Core.Settings;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Settings;

/// <summary><see cref="SharedFavoritesEditor.RestoreAsync"/> (atomic undo of a removal): always on a temporary folder.</summary>
public sealed class SharedFavoritesEditorRestoreTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private string PreferencesPath => _temp.File("preferences.json");

    private SharedFavoritesEditor CreateEditor() => new(PreferencesPath);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private void WritePreferences(string favoritesJson, string? selected = null) =>
        File.WriteAllText(PreferencesPath, $$"""
            {
              "SchemaVersion": 2,
              "SourceCurrency": "EUR",
              "Favorites": {{favoritesJson}},
              "SelectedFavorite": {{(selected is null ? "null" : $"\"{selected}\"")}},
              "FutureField": 42
            }
            """);

    private JsonObject ReadRoot() => (JsonObject)JsonNode.Parse(File.ReadAllText(PreferencesPath))!;

    private string[] ReadFavorites() => ReadRoot()["Favorites"]!.AsArray().Select(n => n!.GetValue<string>()).ToArray();

    [Fact]
    public async Task MissingFile_IsUnavailable_AndNeverCreated()
    {
        Assert.Equal(SharedFavoriteEditResult.Unavailable, await CreateEditor().RestoreAsync("USD", ["USD"], Ct));
        Assert.False(File.Exists(PreferencesPath));
    }

    [Theory]
    [InlineData("USD", new[] { "USD", "GBP", "JPY" })]
    [InlineData("GBP", new[] { "USD", "GBP", "JPY" })]
    [InlineData("JPY", new[] { "USD", "GBP", "JPY" })]
    public async Task PutsTheFavoriteBackAtItsFormerPlace(string code, string[] before)
    {
        string[] current = [.. before.Where(c => c != code)];
        WritePreferences($"[{string.Join(", ", current.Select(c => $"\"{c}\""))}]");

        Assert.Equal(SharedFavoriteEditResult.Added, await CreateEditor().RestoreAsync(code.ToLowerInvariant(), before, Ct));

        Assert.Equal(before, ReadFavorites());
        Assert.Equal(42, ReadRoot()["FutureField"]!.GetValue<int>());
    }

    [Fact]
    public async Task ConcurrentChange_FollowsThePreviousNeighbor()
    {
        // GBP was after USD; meanwhile CHF was added in front and JPY moved first.
        WritePreferences("""["JPY", "CHF", "USD"]""");

        Assert.Equal(SharedFavoriteEditResult.Added, await CreateEditor().RestoreAsync("GBP", ["USD", "GBP", "JPY"], Ct));

        Assert.Equal(["JPY", "CHF", "USD", "GBP"], ReadFavorites());
    }

    [Fact]
    public async Task PreviousNeighborGone_GoesBeforeTheNextOne()
    {
        WritePreferences("""["CHF", "JPY"]""");

        Assert.Equal(SharedFavoriteEditResult.Added, await CreateEditor().RestoreAsync("GBP", ["USD", "GBP", "JPY"], Ct));

        Assert.Equal(["CHF", "GBP", "JPY"], ReadFavorites());
    }

    [Fact]
    public async Task RawListWithDuplicatesAndInvalidEntries_IndexesTheRawList()
    {
        // The raw file keeps a duplicate and an invalid entry (repaired by the app on read): the place is still right.
        WritePreferences("""["usd", "???", "USD", "JPY"]""");

        Assert.Equal(SharedFavoriteEditResult.Added, await CreateEditor().RestoreAsync("GBP", ["USD", "GBP", "JPY"], Ct));

        Assert.Equal(["usd", "GBP", "???", "USD", "JPY"], ReadFavorites());
    }

    [Fact]
    public async Task AlreadyPresent_LeavesFileUntouched()
    {
        WritePreferences("""["USD", "GBP"]""");
        string before = File.ReadAllText(PreferencesPath);

        Assert.Equal(SharedFavoriteEditResult.AlreadyPresent, await CreateEditor().RestoreAsync("gbp", ["USD", "GBP"], Ct));

        Assert.Equal(before, File.ReadAllText(PreferencesPath));
    }

    [Fact]
    public async Task Source_IsRefused()
    {
        WritePreferences("""["USD"]""");

        Assert.Equal(SharedFavoriteEditResult.IsSource, await CreateEditor().RestoreAsync("EUR", ["EUR", "USD"], Ct));

        Assert.Equal(["USD"], ReadFavorites());
    }

    [Fact]
    public async Task FullList_IsLimitReached()
    {
        var full = Enumerable.Range(0, AppPreferences.MaxFavorites).Select(i => $"\"A{(char)('A' + i / 26)}{(char)('A' + i % 26)}\"");
        WritePreferences($"[{string.Join(", ", full)}]");

        Assert.Equal(SharedFavoriteEditResult.LimitReached, await CreateEditor().RestoreAsync("USD", ["USD"], Ct));
    }

    [Fact]
    public async Task InvalidCode_IsRefused()
    {
        WritePreferences("""["USD"]""");

        Assert.Equal(SharedFavoriteEditResult.InvalidCode, await CreateEditor().RestoreAsync("??", ["USD"], Ct));
    }

    [Fact]
    public async Task SelectedFavorite_IsNotRestored()
    {
        WritePreferences("""["USD", "JPY"]""", selected: "USD");

        Assert.Equal(SharedFavoriteEditResult.Added, await CreateEditor().RestoreAsync("GBP", ["USD", "GBP", "JPY"], Ct));

        Assert.Equal("USD", ReadRoot()["SelectedFavorite"]!.GetValue<string>());
    }

    [Fact]
    public void Placement_NotInFormerList_GoesToTheEnd() =>
        Assert.Equal(2, FavoriteRestorePlacement.TargetIndex(["USD"], "GBP", ["USD", "JPY"]));

    [Fact]
    public void Placement_FormerIndexClamped_WhenNoNeighborIsLeft() =>
        Assert.Equal(1, FavoriteRestorePlacement.TargetIndex(["USD", "CHF", "GBP", "JPY", "CAD"], "GBP", ["AUD"]));
}
