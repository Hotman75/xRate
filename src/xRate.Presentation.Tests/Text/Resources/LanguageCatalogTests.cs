using System.Globalization;
using xRate.Presentation.Localization;

namespace xRate.Presentation.Tests.Text.Resources;

public class LanguageCatalogTests
{
    [Fact]
    public void All_HasSevenLanguagesEnglishFirst() =>
        Assert.Equal(
            ["en-US", "fr-FR", "de-DE", "es-ES", "pt-BR", "ja-JP", "zh-Hans"],
            LanguageCatalog.All.Select(l => l.Tag));

    [Fact]
    public void All_TagsMatchAppStringFolders()
    {
        string strings = Path.Combine(ReswStringSource.FindRepoRoot(), "src", "xRate.App", "Strings");
        foreach (var language in LanguageCatalog.All)
        {
            Assert.True(Directory.Exists(Path.Combine(strings, language.Tag)), language.Tag);
        }
    }

    [Theory]
    [InlineData("fr-FR", "fr-FR")]
    [InlineData("FR-fr", "fr-FR")]
    [InlineData("fr", "fr-FR")]
    [InlineData("fr-CH", "fr-FR")]
    [InlineData("pt-PT", "pt-BR")]
    [InlineData("zh-CN", "zh-Hans")]
    [InlineData("ja", "ja-JP")]
    [InlineData(" de-AT ", "de-DE")]
    public void Find_MatchesExactThenPrimary(string tag, string expected) =>
        Assert.Equal(expected, LanguageCatalog.Find(tag)?.Tag);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("it-IT")]
    public void Find_Unknown_IsNull(string? tag) => Assert.Null(LanguageCatalog.Find(tag));

    [Fact]
    public void FormatCultures_AreSpecificCultures()
    {
        foreach (var language in LanguageCatalog.All)
        {
            Assert.False(CultureInfo.GetCultureInfo(language.FormatCulture).IsNeutralCulture, language.Tag);
        }
    }
}
