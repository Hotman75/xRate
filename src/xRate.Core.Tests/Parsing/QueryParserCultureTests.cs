using System.Globalization;
using xRate.Core.Parsing;

namespace xRate.Core.Tests.Parsing;

public class QueryParserCultureTests
{
    private static CultureInfo C(string name) => CultureInfo.GetCultureInfo(name);

    [Theory]
    [InlineData("en-US", "1,234.5 usd to eur", 1234.5)]
    [InlineData("en-US", "1,234 usd eur", 1234)]
    [InlineData("fr-FR", "1,234 usd eur", 1.234)]
    [InlineData("fr-FR", "1 234,5 € en dollars", 1234.5)]
    [InlineData("fr-FR", "1 234,5 € en dollars", 1234.5)]   // espace insécable fine
    [InlineData("fr-FR", "12,5 euros en yens", 12.5)]
    [InlineData("de-DE", "1.234,5 eur nach usd", 1234.5)]
    [InlineData("de-DE", "1.234 EUR USD", 1234)]
    [InlineData("de-DE", "2,5*2 eur in usd", 5)]
    public void SingleTerm_AmountReadInCulture(string culture, string text, double expected)
    {
        Assert.True(QueryParser.TryParse(text, C(culture), out var query));

        Assert.Equal(expected, Assert.Single(query.Terms).Amount, precision: 10);
        Assert.NotNull(query.Target);
    }

    [Theory]
    [InlineData("en-US", "1,000.5 usd + 2.5 eur in gbp", 1000.5, 2.5)]
    [InlineData("fr-FR", "1 000,5 usd + 2,5 eur en gbp", 1000.5, 2.5)]
    [InlineData("de-DE", "1.000,5 usd + 2,5 eur nach gbp", 1000.5, 2.5)]
    public void MixedTerms_AmountsReadInCulture(string culture, string text, double first, double second)
    {
        Assert.True(QueryParser.TryParse(text, C(culture), out var query));

        Assert.Equal(2, query.Terms.Count);
        Assert.Equal(first, query.Terms[0].Amount, precision: 10);
        Assert.Equal(second, query.Terms[1].Amount, precision: 10);
        Assert.Equal("GBP", query.Target?.Value);
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("fr-FR")]
    [InlineData("de-DE")]
    public void PercentAndParentheses_InEveryCulture(string culture)
    {
        Assert.True(QueryParser.TryParse("10+5% usd to eur", C(culture), out var percent));
        Assert.Equal(10.5, Assert.Single(percent.Terms).Amount, precision: 10);

        Assert.True(QueryParser.TryParse("2*(3+4) eur", C(culture), out var parens));
        Assert.Equal(14, Assert.Single(parens.Terms).Amount, precision: 10);
    }
}
