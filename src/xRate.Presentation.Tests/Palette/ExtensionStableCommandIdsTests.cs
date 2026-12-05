using System.Text.RegularExpressions;
using xRate.Presentation.Tests.Localization;

namespace xRate.Presentation.Tests.Palette;

/// <summary>
/// The Command Palette host keys pinning and its recent commands on <c>Command.Id</c>: every command a fallback item swaps
/// in (copy, hidden, initial) must carry the item's stable id (fallback, fallback.2, fallback.3), otherwise a pinned or
/// ranked conversion loses its state as soon as the root search changes.
/// </summary>
public partial class ExtensionStableCommandIdsTests
{
    private static string FallbackItemSource => File.ReadAllText(
        Path.Combine(RepoPaths.ExtProject, "Fallback", "ConversionFallbackItem.cs"));

    [GeneratedRegex(@"new\s+(?<type>\w+Command)\b\s*(\([^)]*\))?\s*(?<id>\{\s*Id\s*=)?")]
    private static partial Regex CommandCreation();

    [Fact]
    public void FallbackItem_EveryCommandCarriesTheStableId()
    {
        MatchCollection creations = CommandCreation().Matches(FallbackItemSource);

        Assert.NotEmpty(creations);
        string[] withoutId = [.. creations.Where(m => !m.Groups["id"].Success).Select(m => m.Value.Trim())];
        Assert.True(withoutId.Length == 0, $"Commands without Id in ConversionFallbackItem: {string.Join(", ", withoutId)}");
    }

    [Fact]
    public void FallbackItem_IdComesFromTheConstructor()
    {
        string source = FallbackItemSource;

        Assert.Contains("_id = id;", source, StringComparison.Ordinal);
        Assert.Contains("new NoOpCommand { Id = id }", source, StringComparison.Ordinal);
    }

    [Fact]
    public void HistoryPages_OneIdPerPair()
    {
        string source = File.ReadAllText(Path.Combine(RepoPaths.ExtProject, "Pages", "HistoryPage.cs"));

        Assert.Contains("$\"{ExtensionIdentity.HistoryCommandId}.{@base.Value}.{quote.Value}\"", source, StringComparison.Ordinal);
    }
}
