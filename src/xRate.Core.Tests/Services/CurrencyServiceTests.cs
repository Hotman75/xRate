using xRate.Core.Services;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Services;

public class CurrencyServiceTests
{
    [Theory]
    [InlineData("EUR")]
    [InlineData("usd")]
    [InlineData("Jpy")]
    [InlineData("XAU")]
    public void IsValidCurrencyCode_KnownCode_ReturnsTrue(string code)
    {
        Assert.True(CurrencyService.IsValidCurrencyCode(code));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("EU")]
    [InlineData("EURO")]
    [InlineData("XXX")]
    [InlineData("E1R")]
    [InlineData("ÉUR")]
    [InlineData(" EU")]
    [InlineData("EUR&quotes=USD")]
    public void IsValidCurrencyCode_InvalidCode_ReturnsFalse(string? code)
    {
        Assert.False(CurrencyService.IsValidCurrencyCode(code));
    }

    [Fact]
    public void CachedConversion_IgnoresNonPositiveRates()
    {
        using var temp = new TempDirectory();
        string cachePath = temp.File("rates_all.json");
        File.WriteAllText(cachePath, """
            {
              "LastUpdate": "2026-11-29T10:00:00Z",
              "Rates": { "EUR": 1, "usd": 1.1, "GBP": 0, "JPY": -3, " ": 2 }
            }
            """);

        var service = new CurrencyService(cachePath);

        Assert.Null(service.GetCachedConversion("EUR", "GBP"));
        Assert.Null(service.GetCachedConversion("JPY", "EUR"));

        var eurUsd = service.GetCachedConversion("EUR", "USD");
        Assert.NotNull(eurUsd);
        Assert.True(eurUsd.IsOffline);
        Assert.Equal(1.1, eurUsd.Rates![0].Rate, precision: 10);
        Assert.Equal("USD", eurUsd.Rates[0].Quote);

        var usdEur = service.GetCachedConversion("usd", "eur");
        Assert.NotNull(usdEur);
        Assert.Equal(1 / 1.1, usdEur.Rates![0].Rate, precision: 10);
    }

    [Fact]
    public void CachedConversion_ExposesLastUpdateAsLocalTime()
    {
        using var temp = new TempDirectory();
        string cachePath = temp.File("rates_all.json");
        File.WriteAllText(cachePath, """{ "LastUpdate": "2026-11-29T10:00:00Z", "Rates": { "EUR": 1, "USD": 1.1 } }""");

        var result = new CurrencyService(cachePath).GetCachedConversion("EUR", "USD");

        var expected = new DateTime(2026, 11, 29, 10, 0, 0, DateTimeKind.Utc).ToLocalTime();
        Assert.Equal(expected, result!.OfflineDate);
    }

    [Fact]
    public void CachedConversion_SameCurrency_ReturnsOne()
    {
        using var temp = new TempDirectory();
        var service = new CurrencyService(temp.File("missing.json"));

        var result = service.GetCachedConversion("CHF", "chf");

        Assert.NotNull(result);
        Assert.Equal(1.0, result.Rates![0].Rate);
    }

    [Fact]
    public void CachedConversion_MissingOrCorruptCache_ReturnsNull()
    {
        using var temp = new TempDirectory();
        string corruptPath = temp.File("corrupt.json");
        File.WriteAllText(corruptPath, "{ not json");

        Assert.Null(new CurrencyService(temp.File("missing.json")).GetCachedConversion("EUR", "USD"));
        Assert.Null(new CurrencyService(corruptPath).GetCachedConversion("EUR", "USD"));
    }
}
