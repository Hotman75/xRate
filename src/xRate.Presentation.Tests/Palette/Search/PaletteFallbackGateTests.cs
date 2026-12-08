using xRate.Presentation.Palette.Search;

namespace xRate.Presentation.Tests.Palette.Search;

public class PaletteFallbackGateTests
{
    [Theory]
    [InlineData("100 usd")]
    [InlineData("100 USD EUR")]
    [InlineData("$100")]
    [InlineData("€")]
    [InlineData("1 btc to eur")]
    [InlineData("100 usd + 50 eur in gbp")]
    [InlineData("1 234,50 € en $")]
    [InlineData("usdeur 10")]
    [InlineData("(10+5%) usd")]
    [InlineData("112 eur = 120 usd")]
    [InlineData("112€＝120$")]
    public void MayBeConversion_True(string query) => Assert.True(PaletteFallbackGate.MayBeConversion(query));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("notepad")]
    [InlineData("usd")]
    [InlineData("100")]
    [InlineData("10/0")]
    [InlineData("C:\\Windows 10")]
    [InlineData("https://example.com/1")]
    [InlineData("user@example.com 2")]
    [InlineData("win 11?")]
    [InlineData("a == 1 b")]
    [InlineData("1 eur = 2 usd = 3 gbp")]
    public void MayBeConversion_False(string? query) => Assert.False(PaletteFallbackGate.MayBeConversion(query));

    [Fact]
    public void MayBeConversion_TooLong_False() =>
        Assert.False(PaletteFallbackGate.MayBeConversion("1 usd " + new string('a', PaletteFallbackGate.MaxLength)));
}
