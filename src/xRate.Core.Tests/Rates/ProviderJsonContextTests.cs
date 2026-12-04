using System.Text.Json;
using xRate.Core.Rates;
using static xRate.Core.Tests.Rates.RateTestHelpers;

namespace xRate.Core.Tests.Rates;

/// <summary>Source-generated JSON on real responses (fixtures).</summary>
public class ProviderJsonContextTests
{
    [Fact]
    public void RateResponseArray_ReadsRealLatestResponse()
    {
        var rows = JsonSerializer.Deserialize(Fixture("frankfurter-rates-latest.json"), ProviderJsonContext.Default.RateResponseArray);

        Assert.NotNull(rows);
        var aud = Assert.Single(rows, r => r.Quote == "AUD");
        Assert.Equal("EUR", aud.Base);
        Assert.Equal("2026-11-30", aud.Date);
        Assert.Equal(1.6499, aud.Rate);
    }

    [Fact]
    public void FrankfurterErrorDto_ReadsRealErrorBody()
    {
        var error = JsonSerializer.Deserialize(Fixture("frankfurter-error-invalid-currency.json"), ProviderJsonContext.Default.FrankfurterErrorDto);

        Assert.NotNull(error);
        Assert.Equal(422, error.Status);
        Assert.Equal("invalid currency: ZZZ", error.Message);
    }
}
