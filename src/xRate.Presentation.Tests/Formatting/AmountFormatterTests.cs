using System.Globalization;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.Tests.Formatting;

public class AmountFormatterTests
{
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");
    private static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");
    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

    private static string FrGroup => Fr.NumberFormat.NumberGroupSeparator;

    [Theory]
    [InlineData(1371.13, "1,371.13")]
    [InlineData(1250, "1,250.00")]
    [InlineData(99999.994, "99,999.99")]
    [InlineData(2142851.4, "2,142,851.40")]
    [InlineData(205312, "205,312.00")]
    [InlineData(0.4821, "0.4821")]
    [InlineData(0.00002134, "0.00002134")]
    [InlineData(-12.5, "-12.50")]
    public void Format_EnUs_TwoDecimalsWhateverTheSize(double amount, string expected) =>
        Assert.Equal(expected, AmountFormatter.Format(amount, En));

    [Fact]
    public void Format_German_UsesCultureSeparators()
    {
        Assert.Equal("1.371,13", AmountFormatter.Format(1371.13, De));
        Assert.Equal("2.142.851,00", AmountFormatter.Format(2142851, De));
    }

    [Fact]
    public void Format_French_UsesCultureGroupSeparator()
    {
        Assert.Equal($"1{FrGroup}371,13", AmountFormatter.Format(1371.13, Fr));
        Assert.Equal($"2{FrGroup}142{FrGroup}851,00", AmountFormatter.Format(2142851, Fr));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Format_Unknown_ReturnsDash(double? amount)
    {
        Assert.Equal(AmountFormatter.Unknown, AmountFormatter.Format(amount, En));
        Assert.Equal(AmountFormatter.Unknown, AmountFormatter.FormatRate(amount, En));
        Assert.Null(AmountFormatter.FormatPlain(amount, En));
        Assert.Null(AmountFormatter.FormatRatePlain(amount, En));
        Assert.Equal(string.Empty, AmountFormatter.FormatEditable(amount, En));
    }

    [Fact]
    public void FormatPlain_NoGrouping_CultureDecimalSeparator()
    {
        Assert.Equal("1371,13", AmountFormatter.FormatPlain(1371.13, Fr));
        Assert.Equal("1371.13", AmountFormatter.FormatPlain(1371.13, En));
        Assert.Equal("2142851,40", AmountFormatter.FormatPlain(2142851.4, De));
        Assert.Equal("0,4821", AmountFormatter.FormatPlain(0.4821, De));
        Assert.Equal("40000000000000000.00", AmountFormatter.FormatPlain(4e16, En));
    }

    [Theory]
    [InlineData(100, "100")]
    [InlineData(1371.13, "1371,13")]
    [InlineData(12.5, "12,5")]
    [InlineData(2142851.4, "2142851,4")]
    [InlineData(0.00002134, "0,00002134")]
    public void FormatEditable_TrimsTrailingZeros(double amount, string expected) =>
        Assert.Equal(expected, AmountFormatter.FormatEditable(amount, Fr));

    [Theory]
    [InlineData(100, "100")]
    [InlineData(90.909, "90.91")]
    [InlineData(1371.1, "1,371.1")]
    [InlineData(2142851.4, "2,142,851.4")]
    [InlineData(0.4821, "0.4821")]
    public void FormatCompact_GroupsAndTrims(double amount, string expected) =>
        Assert.Equal(expected, AmountFormatter.FormatCompact(amount, En));

    [Fact]
    public void FormatRate_FourDecimals()
    {
        Assert.Equal("1,0969", AmountFormatter.FormatRate(1.0969, Fr));
        Assert.Equal("1.0969", AmountFormatter.FormatRatePlain(1.09694, En));
        Assert.Equal("0,00002134", AmountFormatter.FormatRatePlain(0.00002134, Fr));
        Assert.Equal("42,000.0000", AmountFormatter.FormatRate(42000, En));
    }
}
