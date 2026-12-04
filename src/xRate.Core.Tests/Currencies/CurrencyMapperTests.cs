using xRate.Core.Currencies;
using xRate.Core.Helpers;

namespace xRate.Core.Tests.Currencies;

public class CurrencyMapperTests
{
    /// <summary>Built-in list before v2 (frozen copy): none of these codes may disappear.</summary>
    private const string V1Codes =
        "AED AFN ALL AMD ANG AOA ARS AUD AWG AZN BAM BBD BDT BHD BIF BMD BND BOB BRL BSD BTN BWP BYN BZD " +
        "CAD CDF CHF CLP CNH CNY COP CRC CUP CVE CZK DJF DKK DOP DZD EGP ERN ETB EUR FJD FKP GBP GEL GGP " +
        "GHS GIP GMD GNF GTQ GYD HKD HNL HTG HUF IDR ILS IMP INR IQD IRR ISK JEP JMD JOD JPY KES KGS KHR " +
        "KMF KRW KWD KYD KZT LAK LBP LKR LRD LSL LYD MAD MDL MGA MKD MMK MNT MOP MRU MUR MVR MWK MXN MYR " +
        "MZN NAD NGN NIO NOK NPR NZD OMR PAB PEN PGK PHP PKR PLN PYG QAR RON RSD RUB RWF SAR SBD SCR SDG " +
        "SEK SGD SHP SLE SOS SRD SSP STN SVC SYP SZL THB TJS TMT TND TOP TRY TTD TWD TZS UAH UGX USD UYU " +
        "UZS VES VND VUV WST XAF XAG XAU XCD XOF XPF YER ZAR ZMW ZWG";

    [Fact]
    public void SupportedCurrencies_KeepsEveryV1Code()
    {
        var codes = CurrencyMapper.SupportedCurrencies.Select(c => c.IsoCode).ToHashSet();
        var missing = V1Codes.Split(' ').Where(c => !codes.Contains(c)).ToList();
        Assert.Empty(missing);
    }

    [Fact]
    public void SupportedCurrencies_HasNoDuplicateAndIsSorted()
    {
        var codes = CurrencyMapper.SupportedCurrencies.Select(c => c.IsoCode).ToList();
        Assert.Equal(codes.Count, codes.Distinct().Count());
        Assert.Equal(codes.OrderBy(c => c, StringComparer.Ordinal), codes);
    }

    [Theory]
    [InlineData("XPT", CurrencyKind.Metal)]
    [InlineData("XPD", CurrencyKind.Metal)]
    [InlineData("XAU", CurrencyKind.Metal)]
    [InlineData("XAG", CurrencyKind.Metal)]
    [InlineData("BTC", CurrencyKind.Crypto)]
    [InlineData("ETH", CurrencyKind.Crypto)]
    [InlineData("SOL", CurrencyKind.Crypto)]
    [InlineData("XRP", CurrencyKind.Crypto)]
    [InlineData("USDT", CurrencyKind.Crypto)]
    [InlineData("USDC", CurrencyKind.Crypto)]
    [InlineData("EUR", CurrencyKind.Fiat)]
    public void SupportedCurrencies_ContainsMetalsAndCryptos(string code, CurrencyKind kind)
    {
        var item = CurrencyMapper.SupportedCurrencies.Single(c => c.IsoCode == code);
        Assert.Equal(kind, item.Kind);
    }

    [Fact]
    public void SupportedCurrencies_ContainsEveryFrankfurterCryptoAndMetal()
    {
        var fixture = System.Text.Json.JsonDocument.Parse(CatalogFixtures.FrankfurterCurrencies);
        var codes = CurrencyMapper.SupportedCurrencies.ToDictionary(c => c.IsoCode);

        foreach (var entry in fixture.RootElement.EnumerateArray())
        {
            string type = entry.GetProperty("type").GetString()!;
            if (type == "currency") continue;

            string iso = entry.GetProperty("iso_code").GetString()!;
            Assert.True(codes.ContainsKey(iso), $"{iso} missing");
            Assert.Equal(type == "metal" ? CurrencyKind.Metal : CurrencyKind.Crypto, codes[iso].Kind);
            if (type == "crypto") Assert.Equal(entry.GetProperty("name").GetString(), codes[iso].Name);
        }
    }

    [Theory]
    [InlineData("USDT", "USDT")]
    [InlineData("usdt", "USDT")]
    [InlineData(" usdc ", "USDC")]
    [InlineData("AAVE", "AAVE")]
    [InlineData("USDT - Tether", "USDT")]
    [InlineData("usd", "USD")]
    [InlineData("EURO", "EUR")]
    [InlineData("dollars", "DOL")]
    [InlineData("€", "EUR")]
    [InlineData("$", "USD")]
    [InlineData("kr", "SEK")]
    [InlineData("ab", "AB")]
    [InlineData("  ", "")]
    public void Normalize_KeepsKnownLongCodesAndLegacyBehavior(string input, string expected)
    {
        Assert.Equal(expected, CurrencyMapper.Normalize(input));
    }

    [Theory]
    [InlineData("EUR", "eu")]
    [InlineData("USD", "us")]
    [InlineData("GBP", "gb")]
    [InlineData("ANG", "cw")]
    [InlineData("XOF", "un")]
    [InlineData("chf", "ch")]
    public void GetFlagCode_FiatCurrency_ReturnsFlagFile(string code, string expected)
    {
        Assert.Equal(expected, CurrencyMapper.GetFlagCode(code));
    }

    [Theory]
    [InlineData("XAU")]
    [InlineData("XPT")]
    [InlineData("BTC")]
    [InlineData("USDT")]
    [InlineData("ZZZ")]
    [InlineData(null)]
    public void GetFlagCode_AssetWithoutCountry_ReturnsNull(string? code)
    {
        Assert.Null(CurrencyMapper.GetFlagCode(code));
    }

    [Fact]
    public void EveryFiat_HasFlag_AndEveryOtherAsset_HasEmoji()
    {
        foreach (var item in CurrencyMapper.SupportedCurrencies)
        {
            if (item.Kind == CurrencyKind.Fiat)
            {
                Assert.False(item.IsEmoji, item.IsoCode);
                Assert.NotNull(item.FlagCode);
                Assert.Equal($"ms-appx:///Assets/Flags/{item.FlagCode}.png", item.FlagPath);
            }
            else
            {
                Assert.True(item.IsEmoji, item.IsoCode);
                Assert.Null(item.FlagCode);
                Assert.Equal("ms-appx:///Assets/Flags/xx.png", item.FlagPath);
            }
        }
    }

    [Fact]
    public void LegacyEmojisAndSymbols_AreKept()
    {
        var byCode = CurrencyMapper.SupportedCurrencies.ToDictionary(c => c.IsoCode);
        Assert.Equal("🥇", byCode["XAU"].Emoji);
        Assert.Equal("🥈", byCode["XAG"].Emoji);
        Assert.Equal("₿", byCode["BTC"].Emoji);
        Assert.Equal("€", byCode["EUR"].Symbol);
        Assert.Equal("$", byCode["USD"].Symbol);
        Assert.Equal("Euro", byCode["EUR"].Name);
        Assert.Equal("EUR", byCode["EUR"].ToString());
    }

    [Theory]
    [InlineData("usdt", true)]
    [InlineData("XPD", true)]
    [InlineData("EUR", true)]
    [InlineData("EURO", false)]
    [InlineData(null, false)]
    public void IsKnownCode_ChecksBuiltInList(string? code, bool expected)
    {
        Assert.Equal(expected, CurrencyMapper.IsKnownCode(code));
    }
}
