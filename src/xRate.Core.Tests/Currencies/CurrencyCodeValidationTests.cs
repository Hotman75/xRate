using xRate.Core.Services;
using xRate.Core.Tests.Hosting;

namespace xRate.Core.Tests.Currencies;

// Sets the static KnownCodesProvider: must not run in parallel with other tests that read or set it.
[Collection(KnownCodesProviderCollection.Name)]
public class CurrencyCodeValidationTests
{
    [Theory]
    [InlineData("USDT")]
    [InlineData("usdc")]
    [InlineData("XPT")]
    [InlineData("XPD")]
    [InlineData("BTC")]
    [InlineData("AAVE")]
    public void IsValidCurrencyCode_LongCodesMetalsAndCryptos_ReturnsTrue(string code)
    {
        Assert.True(CurrencyService.IsValidCurrencyCode(code));
    }

    [Theory]
    [InlineData(" USDT")]
    [InlineData("USDT ")]
    [InlineData("USDTX")]
    [InlineData("ABCDEF")]
    public void IsValidCurrencyCode_UnknownOrPaddedCode_ReturnsFalse(string code)
    {
        Assert.False(CurrencyService.IsValidCurrencyCode(code));
    }

    [Fact]
    public void IsValidCurrencyCode_UsesKnownCodesProvider()
    {
        // Unique code: the hook is static and other tests may run in parallel.
        const string catalogOnly = "QZXJV";
        var previous = CurrencyService.KnownCodesProvider;
        try
        {
            Assert.False(CurrencyService.IsValidCurrencyCode(catalogOnly));

            CurrencyService.KnownCodesProvider = code => code == catalogOnly;
            Assert.True(CurrencyService.IsValidCurrencyCode(catalogOnly.ToLowerInvariant()));
            Assert.False(CurrencyService.IsValidCurrencyCode("QZXJW"));

            CurrencyService.KnownCodesProvider = _ => throw new InvalidOperationException();
            Assert.False(CurrencyService.IsValidCurrencyCode(catalogOnly));
            Assert.True(CurrencyService.IsValidCurrencyCode("EUR"));
        }
        finally
        {
            CurrencyService.KnownCodesProvider = previous;
        }
    }
}
