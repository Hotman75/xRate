using System.Globalization;
using xRate.Presentation.Palette;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette;

public class PaletteDeepLinksTests
{
    [Fact]
    public void Alert_BuildsTheAppLink()
    {
        Uri? uri = PaletteDeepLinks.Alert(Eur, Usd, 1.08);

        Assert.Equal("xrate://alert?from=EUR&to=USD&rate=1.08", uri!.OriginalString);
        Assert.Equal("xrate", uri.Scheme);
        Assert.Equal("alert", uri.Host);
    }

    [Fact]
    public void Alert_InvariantCultureWhateverTheThread()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            Assert.EndsWith("rate=1.08345", PaletteDeepLinks.Alert(Eur, Usd, 1.0834512)!.OriginalString, StringComparison.Ordinal);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Theory]
    [InlineData(1.0834512, "1.08345")]
    [InlineData(161.23456, "161.235")]
    [InlineData(0.0000123456789, "0.0000123457")]
    [InlineData(1234567.8, "1234568")]
    [InlineData(2, "2")]
    public void Threshold_SixSignificantDigitsNoExponent(double rate, string expected) =>
        Assert.Equal(expected, PaletteDeepLinks.Threshold(rate));

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Alert_InvalidRate_Null(double rate) => Assert.Null(PaletteDeepLinks.Alert(Eur, Usd, rate));

    [Theory]
    [InlineData(1e-20)]
    [InlineData(4e-16)]
    public void Alert_RateRoundedToZero_LeavesTheRateOut(double rate)
    {
        Uri? uri = PaletteDeepLinks.Alert(Eur, Usd, rate);

        Assert.Equal("xrate://alert?from=EUR&to=USD", uri!.OriginalString);
        var request = xRate.Presentation.Launch.ActivationParser.FromProtocol(uri);
        Assert.True(request.CreateAlert);
        Assert.Null(request.AlertRate);
    }

    [Fact]
    public void Alert_SmallestRateKept_StaysPositive() =>
        Assert.EndsWith("rate=0.000000000000001", PaletteDeepLinks.Alert(Eur, Usd, 6e-16)!.OriginalString, StringComparison.Ordinal);

    [Fact]
    public void Alert_SamePairOrEmptyCode_Null()
    {
        Assert.Null(PaletteDeepLinks.Alert(Eur, Eur, 1));
        Assert.Null(PaletteDeepLinks.Alert(default, Usd, 1));
    }
}
