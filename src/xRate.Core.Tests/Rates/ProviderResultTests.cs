using xRate.Core.Rates;

namespace xRate.Core.Tests.Rates;

/// <summary>Fabriques de <see cref="ProviderResult{T}"/>.</summary>
public class ProviderResultTests
{
    [Fact]
    public void Ok_CarriesValue()
    {
        var result = ProviderResult<string>.Ok("x");

        Assert.Equal(ProviderStatus.Ok, result.Status);
        Assert.Equal("x", result.Value);
    }

    [Fact]
    public void NoData_And_Unavailable_HaveNoValue()
    {
        Assert.Equal(new ProviderResult<string>(null, ProviderStatus.NoData), ProviderResult<string>.NoData);
        Assert.Equal(new ProviderResult<string>(null, ProviderStatus.Unavailable), ProviderResult<string>.Unavailable);
    }
}
