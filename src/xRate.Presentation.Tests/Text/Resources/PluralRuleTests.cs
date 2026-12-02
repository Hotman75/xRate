using xRate.Presentation.Text.Resources;

namespace xRate.Presentation.Tests.Text.Resources;

public class PluralRuleTests
{
    [Theory]
    [InlineData("en-US", 0, false)]
    [InlineData("en-US", 1, true)]
    [InlineData("en-US", 2, false)]
    [InlineData("de-DE", 1, true)]
    [InlineData("de-DE", 0, false)]
    [InlineData("es-ES", 1, true)]
    [InlineData("es-ES", 0, false)]
    [InlineData("fr-FR", 0, true)]
    [InlineData("fr-FR", 1, true)]
    [InlineData("fr-FR", 2, false)]
    [InlineData("fr-CA", 0, true)]
    [InlineData("pt-BR", 0, true)]
    [InlineData("pt-BR", 1, true)]
    [InlineData("pt-BR", 5, false)]
    [InlineData("pt-PT", 0, false)]
    [InlineData("pt-PT", 1, true)]
    [InlineData("ja-JP", 1, false)]
    [InlineData("zh-Hans", 1, false)]
    [InlineData("", 1, true)]
    public void IsOne_FollowsLanguage(string tag, int count, bool expected) =>
        Assert.Equal(expected, PluralRule.IsOne(count, tag));
}
