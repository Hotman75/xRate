using System.Globalization;
using xRate.Core.Parsing;

namespace xRate.Core.Tests.Parsing;

/// <summary>Magnitude suffixes ("100k usd", "2 lakh inr", "3万円") and the satoshi unit in <see cref="QueryParser"/>.</summary>
public class QueryMagnitudeTests
{
    private static CultureInfo C(string name) => CultureInfo.GetCultureInfo(name);

    [Theory]
    [InlineData("en-US", "100k usd to eur", 100_000, "USD")]
    [InlineData("en-US", "100K usd to eur", 100_000, "USD")]
    [InlineData("en-US", "100 k usd to eur", 100_000, "USD")]
    [InlineData("en-US", "1.5k usd to eur", 1_500, "USD")]
    [InlineData("fr-FR", "1,5k usd en eur", 1_500, "USD")]
    [InlineData("en-US", "2m usd to eur", 2_000_000, "USD")]
    [InlineData("en-US", "2 m usd to eur", 2_000_000, "USD")]
    [InlineData("en-US", "2mn usd to eur", 2_000_000, "USD")]
    [InlineData("en-US", "3b usd to eur", 3_000_000_000, "USD")]
    [InlineData("en-US", "3bn usd to eur", 3_000_000_000, "USD")]
    [InlineData("en-US", "1t usd to eur", 1_000_000_000_000, "USD")]
    [InlineData("en-US", "2 million usd to eur", 2_000_000, "USD")]
    [InlineData("en-US", "2 billion usd to eur", 2_000_000_000, "USD")]
    [InlineData("en-US", "5 thousand usd to eur", 5_000, "USD")]
    [InlineData("en-US", "2 lakh inr to usd", 200_000, "INR")]
    [InlineData("en-US", "3 crore inr to usd", 30_000_000, "INR")]
    [InlineData("en-US", "3 crores inr to usd", 30_000_000, "INR")]
    [InlineData("en-US", "3万 jpy to usd", 30_000, "JPY")]
    [InlineData("en-US", "2億 jpy to usd", 200_000_000, "JPY")]
    [InlineData("en-US", "5千 cny to usd", 5_000, "CNY")]
    [InlineData("en-US", "1兆 jpy to usd", 1_000_000_000_000, "JPY")]
    [InlineData("de-DE", "2 Mio. eur nach usd", 2_000_000, "EUR")]
    [InlineData("de-DE", "2 Mio eur nach usd", 2_000_000, "EUR")]
    [InlineData("de-DE", "3 Mrd. eur nach usd", 3_000_000_000, "EUR")]
    [InlineData("de-DE", "5 Tsd. eur nach usd", 5_000, "EUR")]
    [InlineData("ru-RU", "2 млн rub to usd", 2_000_000, "RUB")]
    [InlineData("ru-RU", "3 млрд rub to usd", 3_000_000_000, "RUB")]
    [InlineData("fr-FR", "2 milliards eur en usd", 2_000_000_000, "EUR")]
    [InlineData("fr-FR", "2 millions eur en usd", 2_000_000, "EUR")]
    [InlineData("fr-FR", "3 mille eur en usd", 3_000, "EUR")]
    [InlineData("es-ES", "3 mil eur a usd", 3_000, "EUR")]
    public void Magnitude_ScalesTheAmount(string culture, string text, double expected, string currency)
    {
        Assert.True(QueryParser.TryParse(text, C(culture), out var query));

        ConversionTerm term = Assert.Single(query.Terms);
        Assert.Equal(expected, term.Amount, precision: 6);
        Assert.Equal(currency, term.Currency?.Value);
    }

    [Theory]
    [InlineData("en-US", "100kusd to eur", 100_000, "USD")]
    [InlineData("en-US", "2musd to eur", 2_000_000, "USD")]
    [InlineData("en-US", "$5k to eur", 5_000, "USD")]
    [InlineData("en-US", "5k$ to eur", 5_000, "USD")]
    [InlineData("en-US", "3万円 to usd", 30_000, "JPY")]
    public void GluedMagnitude_FollowedByCurrency(string culture, string text, double expected, string currency)
    {
        Assert.True(QueryParser.TryParse(text, C(culture), out var query));

        ConversionTerm term = Assert.Single(query.Terms);
        Assert.Equal(expected, term.Amount, precision: 6);
        Assert.Equal(currency, term.Currency?.Value);
    }

    [Theory]
    [InlineData("en-US", "100kr to eur", 100, "SEK")]   // kr is the krona, not "k" + "r"
    [InlineData("en-US", "5mxn to usd", 5, "MXN")]      // a code wins over "m" + "xn"
    [InlineData("en-US", "5 mxn to usd", 5, "MXN")]
    [InlineData("en-US", "100 btc to usd", 100, "BTC")]
    [InlineData("en-US", "100 thb to usd", 100, "THB")]
    public void CurrencyCodesAndSymbols_AreNeverSplit(string culture, string text, double expected, string currency)
    {
        Assert.True(QueryParser.TryParse(text, C(culture), out var query));

        ConversionTerm term = Assert.Single(query.Terms);
        Assert.Equal(expected, term.Amount, precision: 6);
        Assert.Equal(currency, term.Currency?.Value);
    }

    [Fact]
    public void Magnitude_InSumsAndTarget()
    {
        Assert.True(QueryParser.TryParse("1k usd + 2k eur to gbp", C("en-US"), out var query));

        Assert.Equal(2, query.Terms.Count);
        Assert.Equal(1_000, query.Terms[0].Amount, precision: 6);
        Assert.Equal(2_000, query.Terms[1].Amount, precision: 6);
        Assert.Equal("GBP", query.Target?.Value);
    }

    [Theory]
    [InlineData("en-US", "100 m usd", 100_000_000, "USD")]
    [InlineData("en-US", "100 M usd", 100_000_000, "USD")]
    [InlineData("en-US", "$5 m", 5_000_000, "USD")]
    [InlineData("en-US", "5 m $", 5_000_000, "USD")]
    [InlineData("en-US", "5 b to eur", 5_000_000_000, null)]       // currency named in the target
    [InlineData("en-US", "100 k sats to usd", 0.001, "BTC")]       // sub-unit counts as a currency
    [InlineData("en-US", "1 t usd", 1_000_000_000_000, "USD")]
    [InlineData("en-US", "100k", 100_000, null)]                   // glued: always a magnitude
    [InlineData("en-US", "5m", 5_000_000, null)]
    [InlineData("en-US", "2 million", 2_000_000, null)]            // whole words are not concerned
    public void SeparatedSingleLetter_WithACurrencyOrGlued_IsAMagnitude(string culture, string text, double expected, string? currency)
    {
        Assert.True(QueryParser.TryParse(text, C(culture), out var query));

        ConversionTerm term = Assert.Single(query.Terms);
        Assert.Equal(expected, term.Amount, precision: 6);
        Assert.Equal(currency, term.Currency?.Value);
    }

    [Theory]
    [InlineData("en-US", "100 m")]     // typing "100 mxn"
    [InlineData("en-US", "100 M")]
    [InlineData("en-US", "5 b")]       // typing "5 bgn"
    [InlineData("en-US", "5 k")]
    [InlineData("en-US", "2 t")]       // typing "2 try"
    [InlineData("en-US", "1.5 m")]
    [InlineData("en-US", "100 m + 5")]
    public void SeparatedSingleLetter_WithoutCurrency_IsNotAMagnitude(string culture, string text)
    {
        QueryParseResult result = QueryParser.Parse(text, C(culture));

        Assert.Equal(QueryParseStatus.UnknownCurrency, result.Status);
        Assert.Equal(text.Split(' ')[1], result.Detail);
    }

    [Theory]
    [InlineData("en-US", "k usd to eur")]       // no amount before the suffix
    [InlineData("en-US", "100 usd k")]          // suffix not after a number
    [InlineData("en-US", "100 xyz to eur")]     // unknown word stays unknown
    public void Magnitude_NotAfterANumber_IsNotApplied(string culture, string text)
    {
        Assert.Equal(QueryParseStatus.UnknownCurrency, QueryParser.Parse(text, C(culture)).Status);
    }

    [Fact]
    public void Exponent_IsStillUnknown()
    {
        QueryParseResult result = QueryParser.Parse("1e3 usd", C("en-US"));

        Assert.Equal(QueryParseStatus.UnknownCurrency, result.Status);
        Assert.Equal("e", result.Detail);
    }

    [Theory]
    [InlineData("en-US", "1 billion usd", 1e9)]
    [InlineData("en-GB", "1 billion usd", 1e9)]
    [InlineData("pt-BR", "1 bilhão usd", 1e9)]
    [InlineData("es-ES", "1 billón usd", 1e12)]
    [InlineData("de-DE", "1 Billion usd", 1e12)]
    [InlineData("fr-FR", "1 billion usd", 1e12)]
    public void Billion_FollowsTheScaleOfTheCulture(string culture, string text, double expected)
    {
        Assert.True(QueryParser.TryParse(text, C(culture), out var query));

        Assert.Equal(expected, Assert.Single(query.Terms).Amount, precision: 3);
    }

    [Fact]
    public void Mil_IsOnlyAThousandInSpanishAndPortuguese()
    {
        Assert.True(QueryParser.TryParse("3 mil brl to usd", C("pt-BR"), out var query));
        Assert.Equal(3_000, Assert.Single(query.Terms).Amount, precision: 6);

        Assert.Equal(QueryParseStatus.UnknownCurrency, QueryParser.Parse("3 mil usd to eur", C("en-US")).Status);
    }

    [Theory]
    [InlineData("en-US", "100000 sats to usd", 0.001)]
    [InlineData("en-US", "100000 sat to usd", 0.001)]
    [InlineData("en-US", "100000sats to usd", 0.001)]
    [InlineData("en-US", "1 satoshi to usd", 1e-8)]
    [InlineData("en-US", "100k sats to usd", 0.001)]
    [InlineData("fr-FR", "100 000 sats en eur", 0.001)]
    public void Satoshis_AreReadAsBitcoin(string culture, string text, double expected)
    {
        Assert.True(QueryParser.TryParse(text, C(culture), out var query));

        ConversionTerm term = Assert.Single(query.Terms);
        Assert.Equal(expected, term.Amount, precision: 12);
        Assert.Equal("BTC", term.Currency?.Value);
    }

    [Fact]
    public void Satoshis_AsTarget_MeanBitcoin()
    {
        Assert.True(QueryParser.TryParse("100 usd to sats", C("en-US"), out var query));

        Assert.Equal("BTC", query.Target?.Value);
        Assert.Equal(100, Assert.Single(query.Terms).Amount, precision: 6);
    }

    [Theory]
    [InlineData("k", 3)]
    [InlineData("M", 6)]
    [InlineData("lakh", 5)]
    [InlineData("crore", 7)]
    [InlineData("万", 4)]
    [InlineData("億", 8)]
    [InlineData("Mio", 6)]
    [InlineData("Mrd", 9)]
    [InlineData("млн", 6)]
    public void TryGetExponent_KnownSuffixes(string word, int expected)
    {
        Assert.True(MagnitudeSuffixes.TryGetExponent(word, C("en-US"), out int exponent));
        Assert.Equal(expected, exponent);
    }

    [Theory]
    [InlineData("kr")]
    [InlineData("usd")]
    [InlineData("cr")]
    [InlineData("")]
    [InlineData(null)]
    public void TryGetExponent_OtherWords(string? word)
    {
        Assert.False(MagnitudeSuffixes.TryGetExponent(word, C("en-US"), out _));
    }
}
