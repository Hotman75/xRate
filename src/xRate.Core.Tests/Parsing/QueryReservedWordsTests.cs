using xRate.Core.Currencies;
using xRate.Core.Parsing;

namespace xRate.Core.Tests.Parsing;

/// <summary>
/// <see cref="QueryReservedWords.StartsReservedWord"/> and <see cref="CurrencyAliases.StartsNameOfOtherCurrency"/>:
/// words a code completion must not take for the start of a currency code.
/// </summary>
public class QueryReservedWordsTests
{
    [Theory]
    [InlineData("to")]
    [InlineData("ve")] // vers
    [InlineData("na")] // nach
    [InlineData("on")]
    [InlineData("au")]
    [InlineData("as")]
    [InlineData("of")]
    [InlineData("ye")] // yesterday
    [InlineData("hi")] // hier
    [InlineData("ma")] // mar, may, mai, mars
    [InlineData("no")] // nov
    [InlineData("Dé")] // déc, case- and accent-insensitive
    [InlineData("okt")] // de: Oktober
    [InlineData("ene")] // es: enero
    [InlineData("fev")] // pt: fevereiro
    public void StartsReservedWord_True(string word) => Assert.True(QueryReservedWords.StartsReservedWord(word));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("us")]
    [InlineData("gb")]
    [InlineData("eu")]
    [InlineData("xo")]
    public void StartsReservedWord_False(string? word) => Assert.False(QueryReservedWords.StartsReservedWord(word));

    [Theory]
    [InlineData("ye", "YER")] // yen
    [InlineData("do", "DOP")] // dollar
    [InlineData("ba", "BAM")] // baht
    [InlineData("ru", "RUB")] // rupee
    [InlineData("pe", "PEN")] // peso (ambiguous)
    [InlineData("kr", "KRW")] // krone (ambiguous)
    public void StartsNameOfOtherCurrency_True(string word, string code) =>
        Assert.True(CurrencyAliases.StartsNameOfOtherCurrency(word, CurrencyCode.Parse(code)));

    [Theory]
    [InlineData("us", "USD")] // us dollar: same currency
    [InlineData("us", "USDT")] // us dollar, usd coin: their codes start with "us" too
    [InlineData("gb", "GBP")]
    public void StartsNameOfOtherCurrency_False(string word, string code) =>
        Assert.False(CurrencyAliases.StartsNameOfOtherCurrency(word, CurrencyCode.Parse(code)));
}
