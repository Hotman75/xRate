using xRate.Core.Currencies;

namespace xRate.Core.Tests.Currencies;

public class CurrencyCodeTests
{
    [Theory]
    [InlineData("EUR", "EUR")]
    [InlineData("usd", "USD")]
    [InlineData("usdt", "USDT")]
    [InlineData(" Aave ", "AAVE")]
    [InlineData("XAU", "XAU")]
    [InlineData("abcde", "ABCDE")]
    public void TryParse_ValidText_ReturnsUppercaseCode(string text, string expected)
    {
        Assert.True(CurrencyCode.TryParse(text, out var code));
        Assert.Equal(expected, code.Value);
        Assert.False(code.IsEmpty);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("EU")]
    [InlineData("ABCDEF")]
    [InlineData("E1R")]
    [InlineData("ÉUR")]
    [InlineData("US D")]
    [InlineData("EUR&quotes=USD")]
    public void TryParse_InvalidText_ReturnsFalse(string? text)
    {
        Assert.False(CurrencyCode.TryParse(text, out var code));
        Assert.True(code.IsEmpty);
    }

    [Fact]
    public void Parse_InvalidText_Throws()
    {
        Assert.Throws<FormatException>(() => CurrencyCode.Parse("E"));
    }

    [Fact]
    public void Default_IsEmpty()
    {
        CurrencyCode code = default;
        Assert.True(code.IsEmpty);
        Assert.Equal(string.Empty, code.Value);
        Assert.Equal(string.Empty, code.ToString());
    }

    [Fact]
    public void Equality_IsCaseInsensitiveThroughParse()
    {
        Assert.Equal(CurrencyCode.Parse("usdt"), CurrencyCode.Parse("USDT"));
        string asString = CurrencyCode.Parse("eur");
        Assert.Equal("EUR", asString);
    }
}
