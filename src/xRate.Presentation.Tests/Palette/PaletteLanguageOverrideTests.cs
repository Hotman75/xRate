using xRate.Presentation.Palette;

namespace xRate.Presentation.Tests.Palette;

/// <summary>Phase 11 V10 / Q4 : langue de l'app (<c>LanguageOverride</c>) lue dans preferences.json par l'extension.</summary>
public class PaletteLanguageOverrideTests
{
    [Theory]
    [InlineData("""{"LanguageOverride":"fr-FR"}""", "fr-FR")]
    [InlineData("""{"LanguageOverride":"fr"}""", "fr-FR")]
    [InlineData("""{"languageOverride":"ja-JP"}""", "ja-JP")]
    [InlineData("""{"LanguageOverride":"zh-Hans"}""", "zh-Hans")]
    [InlineData("""{"ChartRange":"Decade","LanguageOverride":"de-DE","Favorites":["USD"]}""", "de-DE")]
    public void FromPreferencesJson_SupportedLanguage(string json, string expected) =>
        Assert.Equal(expected, PaletteLanguageOverride.FromPreferencesJson(json));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("""{"Favorites":["USD"]}""")]
    [InlineData("""{"LanguageOverride":null}""")]
    [InlineData("""{"LanguageOverride":""}""")]
    [InlineData("""{"LanguageOverride":42}""")]
    [InlineData("""{"LanguageOverride":"ko-KR"}""")]
    public void FromPreferencesJson_SystemDefault(string? json) =>
        Assert.Null(PaletteLanguageOverride.FromPreferencesJson(json));

    [Fact]
    public void Resolve_MatchesPrimarySubtag()
    {
        Assert.Equal("pt-BR", PaletteLanguageOverride.Resolve("pt"));
        Assert.Null(PaletteLanguageOverride.Resolve(null));
    }
}
