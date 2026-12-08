using System.Globalization;
using xRate.Core.Currencies;
using xRate.Core.Parsing;

namespace xRate.Core.Tests.Parsing;

/// <summary>Currency names and connectors in German, Spanish, Portuguese, Japanese and Chinese; Unicode digits.</summary>
public class QueryLanguagesTests
{
    private static CultureInfo C(string name) => CultureInfo.GetCultureInfo(name);

    [Theory]
    [InlineData("Pfund", "GBP")]
    [InlineData("britische Pfund", "GBP")]
    [InlineData("Schweizer Franken", "CHF")]
    [InlineData("Franken", "CHF")]
    [InlineData("schwedische Kronen", "SEK")]
    [InlineData("japanischer Yen", "JPY")]
    [InlineData("dólar", "USD")]
    [InlineData("dólares", "USD")]
    [InlineData("libras esterlinas", "GBP")]
    [InlineData("peso mexicano", "MXN")]
    [InlineData("pesos argentinos", "ARS")]
    [InlineData("dólares canadienses", "CAD")]
    [InlineData("corona sueca", "SEK")]
    [InlineData("real brasileño", "BRL")]
    [InlineData("iene", "JPY")]
    [InlineData("libra esterlina", "GBP")]
    [InlineData("coroa sueca", "SEK")]
    [InlineData("real brasileiro", "BRL")]
    [InlineData("prata", "XAG")]
    [InlineData("ドル", "USD")]
    [InlineData("円", "JPY")]
    [InlineData("ユーロ", "EUR")]
    [InlineData("ポンド", "GBP")]
    [InlineData("スイスフラン", "CHF")]
    [InlineData("メキシコペソ", "MXN")]
    [InlineData("美元", "USD")]
    [InlineData("人民币", "CNY")]
    [InlineData("欧元", "EUR")]
    [InlineData("日元", "JPY")]
    [InlineData("港币", "HKD")]
    [InlineData("瑞典克朗", "SEK")]
    [InlineData("比特币", "BTC")]
    [InlineData("pesos chilenos", "CLP")]
    [InlineData("zloty", "PLN")]
    public void TryGetCode_NamesInOtherLanguages(string name, string expected)
    {
        Assert.True(CurrencyAliases.TryGetCode(name, out var code));
        Assert.Equal(expected, code.Value);
    }

    [Theory]
    [InlineData("plata")]     // es: silver or money
    [InlineData("franco")]
    [InlineData("corona")]
    [InlineData("coroa")]
    [InlineData("Kronen")]
    [InlineData("ペソ")]
    [InlineData("フラン")]
    [InlineData("比索")]
    [InlineData("法郎")]
    [InlineData("克朗")]
    public void AmbiguousNames_InOtherLanguages(string name)
    {
        Assert.False(CurrencyAliases.TryGetCode(name, out _));
        Assert.True(CurrencyAliases.IsAmbiguous(name));
    }

    [Theory]
    [InlineData("de-DE", "100 Pfund in Euro", "GBP", "EUR")]
    [InlineData("de-DE", "100 Franken nach Euro", "CHF", "EUR")]
    [InlineData("de-DE", "100 Dollar zu Euro", "USD", "EUR")]
    [InlineData("es-ES", "100 dólares a euros", "USD", "EUR")]
    [InlineData("es-ES", "100 libras en pesos mexicanos", "GBP", "MXN")]
    [InlineData("pt-BR", "100 reais para dólares", "BRL", "USD")]
    [InlineData("pt-BR", "100 dólares pra reais", "USD", "BRL")]
    [InlineData("ja-JP", "100ドル→円", "USD", "JPY")]
    [InlineData("ja-JP", "100 ドル to 円", "USD", "JPY")]
    [InlineData("zh-CN", "100美元兑换成人民币", "USD", "CNY")]
    [InlineData("zh-CN", "100美元换成欧元", "USD", "EUR")]
    [InlineData("zh-CN", "100美元到日元", "USD", "JPY")]
    public void Sentences_InOtherLanguages(string culture, string text, string from, string to)
    {
        Assert.True(QueryParser.TryParse(text, C(culture), out var query));

        Assert.Equal(from, Assert.Single(query.Terms).Currency?.Value);
        Assert.Equal(to, query.Target?.Value);
    }

    [Theory]
    [InlineData("en-US", "１００ usd to eur", 100)]          // fullwidth
    [InlineData("en-US", "١٢٣ usd to eur", 123)]             // Arabic-Indic
    [InlineData("en-US", "۱۲۳ usd to eur", 123)]             // Persian
    [InlineData("en-US", "१२३ usd to eur", 123)]             // Devanagari
    [InlineData("en-US", "১২৩ usd to eur", 123)]             // Bengali
    [InlineData("en-US", "๑๒๓ usd to eur", 123)]             // Thai
    [InlineData("ja-JP", "１００ドル to 円", 100)]
    [InlineData("fr-FR", "１２,５ usd en eur", 12.5)]
    public void UnicodeDigits_AreRead(string culture, string text, double expected)
    {
        Assert.True(QueryParser.TryParse(text, C(culture), out var query));

        Assert.Equal(expected, Assert.Single(query.Terms).Amount, precision: 10);
    }
}
