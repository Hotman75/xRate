using xRate.Presentation.Palette;

namespace xRate.Presentation.Tests.Palette.LotE;

/// <summary>Lot E (E8) : texte du presse-papiers lu comme une requête.</summary>
public class ClipboardQueryTests
{
    [Theory]
    [InlineData(null, null)]
    [InlineData("   ", null)]
    [InlineData("  100 usd \r\n", "100 usd")]
    [InlineData("\r\n\r\n$50\r\nother", "$50")]
    [InlineData("12\t€", "12 €")]
    public void Normalize(string? clipboard, string? expected) =>
        Assert.Equal(expected, ClipboardQuery.Normalize(clipboard));

    [Fact]
    public void Normalize_TooLong_Null() =>
        Assert.Null(ClipboardQuery.Normalize(new string('9', ClipboardQuery.MaxLength + 1)));
}
