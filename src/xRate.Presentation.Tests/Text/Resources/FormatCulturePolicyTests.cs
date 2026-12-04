using System.Globalization;
using xRate.Presentation.Localization;

namespace xRate.Presentation.Tests.Text.Resources;

public class FormatCulturePolicyTests
{
    private static readonly CultureInfo FrCh = CultureInfo.GetCultureInfo("fr-CH");

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void NoOverride_KeepsRegional(string? languageOverride) =>
        Assert.Same(FrCh, FormatCulturePolicy.Resolve(languageOverride, FrCh));

    [Fact]
    public void SameLanguage_KeepsRegional() =>
        Assert.Same(FrCh, FormatCulturePolicy.Resolve("fr-FR", FrCh));

    [Theory]
    [InlineData("de-DE", "de-DE")]
    [InlineData("zh-Hans", "zh-CN")]
    [InlineData("ja", "ja-JP")]
    [InlineData("it-IT", "it-IT")]
    [InlineData("it", "it-IT")]
    public void OtherLanguage_UsesItsCulture(string languageOverride, string expected) =>
        Assert.Equal(expected, FormatCulturePolicy.Resolve(languageOverride, FrCh).Name);

    [Fact]
    public void UnknownTag_KeepsRegional() =>
        Assert.Same(FrCh, FormatCulturePolicy.Resolve("not a culture!", FrCh));

    [Fact]
    public void NullRegional_Throws() =>
        Assert.Throws<ArgumentNullException>(() => FormatCulturePolicy.Resolve("fr-FR", null!));
}
