using System.Globalization;
using xRate.Core.Currencies;
using xRate.Core.Parsing;

namespace xRate.Core.Tests.Parsing;

/// <summary>One-typo tolerance on currency names and codes, reported in <see cref="ConversionQuery.Corrections"/>.</summary>
public class QueryTypoToleranceTests
{
    private static CultureInfo C(string name) => CultureInfo.GetCultureInfo(name);

    [Theory]
    [InlineData("en-US", "100 dollrs to eur", "dollrs", "USD")]       // deletion
    [InlineData("en-US", "100 dollr to eur", "dollr", "USD")]
    [InlineData("en-US", "100 usd to euors", "euors", "EUR")]          // adjacent swap
    [InlineData("en-US", "100 bitcion to usd", "bitcion", "BTC")]
    [InlineData("fr-FR", "100 eruos en dollars", "eruos", "EUR")]
    [InlineData("fr-FR", "100 dollards en euros", "dollards", "USD")]  // insertion
    [InlineData("en-US", "100 uds to eur", "uds", "USD")]              // swapped code letters
    [InlineData("fr-FR", "100 eru en usd", "eru", "EUR")]
    public void OneTypo_IsCorrected(string culture, string text, string typed, string expected)
    {
        Assert.True(QueryParser.TryParse(text, C(culture), out var query));

        Assert.True(query.IsCorrected);
        QueryCorrection correction = Assert.Single(query.Corrections);
        Assert.Equal(typed, correction.Typed);
        Assert.Equal(expected, correction.Currency.Value);
        Assert.False(string.IsNullOrEmpty(correction.Suggestion));
    }

    [Theory]
    [InlineData("en-US", "100 usd to eur")]
    [InlineData("en-US", "100 dollars to euros")]
    [InlineData("fr-FR", "100 € en yens")]
    [InlineData("en-US", "100 dolars to eur")]   // "dólar" (es) with a plural "s": an exact name, not a typo
    public void ExactInput_IsNotCorrected(string culture, string text)
    {
        Assert.True(QueryParser.TryParse(text, C(culture), out var query));

        Assert.False(query.IsCorrected);
        Assert.Empty(query.Corrections);
    }

    [Theory]
    [InlineData("100 xyz")]            // valid code shape, not a near swap of a code
    [InlineData("100 usd please")]
    [InlineData("100 pesso to usd")]   // close to an ambiguous word: never guessed
    [InlineData("100 dolrz to eur")]   // two edits
    [InlineData("100 usx to eur")]     // codes: substitutions are not guessed
    public void TooFarOrAmbiguous_StaysUnknown(string text)
    {
        Assert.Equal(QueryParseStatus.UnknownCurrency, QueryParser.Parse(text, C("en-US")).Status);
    }

    [Theory]
    [InlineData("eur")]
    [InlineData("usd")]
    [InlineData("dollar")]
    [InlineData("peso")]
    [InlineData("to")]
    [InlineData("en")]
    [InlineData("ab")]
    [InlineData("")]
    [InlineData(null)]
    public void TryCorrectTypo_KnownOrShortWords_AreNotCorrected(string? word)
    {
        Assert.False(CurrencyAliases.TryCorrectTypo(word, out _, out _));
    }

    [Theory]
    [InlineData("abc", "acb", true)]
    [InlineData("abc", "ab", true)]
    [InlineData("abc", "abcd", true)]
    [InlineData("abc", "abd", true)]
    [InlineData("abc", "abc", false)]
    [InlineData("abc", "cba", false)]
    [InlineData("abc", "a", false)]
    public void EditDistance_IsOneEdit(string a, string b, bool expected)
    {
        Assert.Equal(expected, EditDistance.IsOneEdit(a, b));
    }

    [Theory]
    [InlineData("abc", "bac", true)]
    [InlineData("abc", "abd", false)]
    [InlineData("abc", "abc", false)]
    public void EditDistance_IsAdjacentSwap(string a, string b, bool expected)
    {
        Assert.Equal(expected, EditDistance.IsAdjacentSwap(a, b));
    }
}
