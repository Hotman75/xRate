using System.Globalization;
using xRate.Core.Settings;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Settings;

/// <summary>
/// Compact.Width / Compact.Height of preferences.json (size chosen by resizing the compact window):
/// null by default, read back, both or none, kept within bounds.
/// </summary>
public sealed class CompactSizePreferencesTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private string PreferencesPath => _temp.File("preferences.json");

    private PreferencesService Create() =>
        new(PreferencesPath, _temp.File("settings.json"), new ManualTimeProvider(Start), new RegionInfo("FR"));

    private CompactPreferences Read(string compactJson)
    {
        File.WriteAllText(PreferencesPath, $$"""{ "SchemaVersion": 2, "Favorites": ["USD"], "Compact": {{compactJson}} }""");
        return Create().Current.Compact;
    }

    [Fact]
    public void Defaults_AutomaticSize()
    {
        var compact = new CompactPreferences();

        Assert.Null(compact.Width);
        Assert.Null(compact.Height);
    }

    [Fact]
    public void FileWithoutSize_StaysAutomatic()
    {
        var compact = Read("""{ "AlwaysOnTop": true }""");

        Assert.Null(compact.Width);
        Assert.Null(compact.Height);
    }

    [Fact]
    public void SavedSize_IsReadBack()
    {
        var compact = Read("""{ "Width": 420, "Height": 260 }""");

        Assert.Equal(420, compact.Width);
        Assert.Equal(260, compact.Height);
    }

    [Theory]
    [InlineData("""{ "Width": 420 }""")]
    [InlineData("""{ "Height": 260 }""")]
    [InlineData("""{ "Width": 0, "Height": 260 }""")]
    [InlineData("""{ "Width": 420, "Height": -5 }""")]
    public void IncompleteOrInvalidSize_BackToAutomatic(string compactJson)
    {
        var compact = Read(compactJson);

        Assert.Null(compact.Width);
        Assert.Null(compact.Height);
    }

    [Fact]
    public void OutOfBoundsSize_IsClamped()
    {
        var small = Read("""{ "Width": 50, "Height": 20 }""");
        Assert.Equal(CompactPreferences.MinWidth, small.Width);
        Assert.Equal(CompactPreferences.MinHeight, small.Height);

        var large = Read("""{ "Width": 99999, "Height": 99999 }""");
        Assert.Equal(CompactPreferences.MaxWidth, large.Width);
        Assert.Equal(CompactPreferences.MaxHeight, large.Height);
    }
}
