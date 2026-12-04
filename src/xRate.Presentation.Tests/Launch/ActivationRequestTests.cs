using xRate.Presentation.Launch;

namespace xRate.Presentation.Tests.Launch;

public class ActivationRequestTests
{
    [Fact]
    public void None_HasNoPair()
    {
        Assert.Null(ActivationRequest.None.Base);
        Assert.Null(ActivationRequest.None.Quote);
        Assert.False(ActivationRequest.None.HasPair);
    }

    [Theory]
    [InlineData("EUR", "USD", true)]
    [InlineData("eur", "usd", true)]
    [InlineData("EUR", null, false)]
    [InlineData(null, "USD", false)]
    [InlineData("", "USD", false)]
    [InlineData("EUR", "  ", false)]
    [InlineData("EUROPE", "USD", false)]
    [InlineData("EUR", "U$D", false)]
    public void HasPair_RequiresTwoValidCodes(string? @base, string? quote, bool expected) =>
        Assert.Equal(expected, new ActivationRequest(@base, quote).HasPair);
}
