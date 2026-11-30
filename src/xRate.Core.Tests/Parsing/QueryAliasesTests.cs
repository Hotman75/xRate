using xRate.Core.Currencies;

namespace xRate.Core.Tests.Parsing;

/// <summary>Tests de <see cref="CurrencyAliases"/> (noms, connecteurs, symboles) utilisés par le parseur de requêtes.</summary>
public class QueryAliasesTests
{
    [Theory]
    [InlineData("dollar", "USD")]
    [InlineData("Dollars", "USD")]
    [InlineData("euro", "EUR")]
    [InlineData("EUROS", "EUR")]
    [InlineData("livre sterling", "GBP")]
    [InlineData("livres  sterling", "GBP")]
    [InlineData("pounds", "GBP")]
    [InlineData("yen", "JPY")]
    [InlineData("yens", "JPY")]
    [InlineData("yèns", "JPY")]
    [InlineData("franc suisse", "CHF")]
    [InlineData("francs suisses", "CHF")]
    [InlineData("Swiss Francs", "CHF")]
    [InlineData("bitcoin", "BTC")]
    [InlineData("ether", "ETH")]
    [InlineData("or", "XAU")]
    [InlineData("gold", "XAU")]
    [InlineData("silver", "XAG")]
    [InlineData("once d'argent", "XAG")]
    [InlineData("onces d’argent", "XAG")]
    [InlineData("dollar américain", "USD")]
    [InlineData("réal brésilien", "BRL")]
    [InlineData("reais", "BRL")]
    [InlineData("couronnes suédoises", "SEK")]
    public void TryGetCode_KnownNames(string name, string expected)
    {
        Assert.True(CurrencyAliases.TryGetCode(name, out var code));
        Assert.Equal(expected, code.Value);
    }

    [Theory]
    [InlineData("argent")]   // ambigu : argent (monnaie) ou argent (métal)
    [InlineData("franc")]
    [InlineData("francs")]
    [InlineData("peso")]
    public void AmbiguousNames_AreNotMapped(string name)
    {
        Assert.False(CurrencyAliases.TryGetCode(name, out _));
        Assert.True(CurrencyAliases.IsAmbiguous(name));
    }

    [Theory]
    [InlineData("usd")]
    [InlineData("hello")]
    [InlineData("")]
    [InlineData(null)]
    public void TryGetCode_UnknownNames(string? name)
    {
        Assert.False(CurrencyAliases.TryGetCode(name, out _));
    }

    [Theory]
    [InlineData("to")]
    [InlineData("TO")]
    [InlineData("in")]
    [InlineData("into")]
    [InlineData("en")]
    [InlineData("vers")]
    [InlineData("nach")]
    [InlineData("a")]
    [InlineData("à")]
    [InlineData("para")]
    [InlineData("em")]
    [InlineData("→")]
    [InlineData("=")]
    [InlineData("に")]
    [InlineData("换成")]
    [InlineData("到")]
    public void IsConnector_AllLanguages(string word)
    {
        Assert.True(CurrencyAliases.IsConnector(word));
    }

    [Theory]
    [InlineData("usd")]
    [InlineData("euro")]
    [InlineData("ver")]
    public void IsConnector_RejectsOtherWords(string word)
    {
        Assert.False(CurrencyAliases.IsConnector(word));
    }

    [Theory]
    [InlineData("$", "USD")]
    [InlineData("€", "EUR")]
    [InlineData("£", "GBP")]
    [InlineData("R$", "BRL")]
    [InlineData("kr", "SEK")]
    [InlineData("₿", "BTC")]
    public void TryGetSymbol_KnownSymbols(string symbol, string expected)
    {
        Assert.True(CurrencyAliases.TryGetSymbol(symbol, out var code));
        Assert.Equal(expected, code.Value);
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("usd")]
    [InlineData("₳")]
    public void TryGetSymbol_UnknownSymbols(string symbol)
    {
        Assert.False(CurrencyAliases.TryGetSymbol(symbol, out _));
    }

    [Fact]
    public void MatchGluedConnector_FindsLongest()
    {
        Assert.Equal(2, CurrencyAliases.MatchGluedConnector("usd->eur", 3));
        Assert.Equal(2, CurrencyAliases.MatchGluedConnector("美元换成欧元", 2));
        Assert.Equal(0, CurrencyAliases.MatchGluedConnector("usd eur", 3));
        Assert.Equal(0, CurrencyAliases.MatchGluedConnector("-", 0));
    }
}
