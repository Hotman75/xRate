using System.Globalization;
using xRate.Core.Helpers;

namespace xRate.Core.Tests.Helpers;

public class RateFormatterTests
{
    // Même format d'affichage que l'App (séparateur de milliers : espace).
    private static readonly NumberFormatInfo DisplayFormat = CreateDisplayFormat();

    private static NumberFormatInfo CreateDisplayFormat()
    {
        var format = (NumberFormatInfo)CultureInfo.InvariantCulture.NumberFormat.Clone();
        format.NumberGroupSeparator = " ";
        return format;
    }

    public static TheoryData<double> NormalValues =>
    [
        0,
        1,
        1.5,
        -2.5,
        1.08765,
        1234.5678,
        1_000_000,
        98765432109876.54,
    ];

    [Theory]
    [MemberData(nameof(NormalValues))]
    public void Format_NormalValues_MatchStandardNumericFormat(double value)
    {
        Assert.Equal(value.ToString("N2", DisplayFormat), RateFormatter.Format(value, 2, DisplayFormat));
        Assert.Equal(value.ToString("N4", DisplayFormat), RateFormatter.Format(value, 4, DisplayFormat));
    }

    [Theory]
    [MemberData(nameof(NormalValues))]
    public void FormatRaw_NormalValues_MatchFixedPointFormat(double value)
    {
        Assert.Equal(value.ToString("F2", CultureInfo.InvariantCulture), RateFormatter.FormatRaw(value, 2));
        Assert.Equal(value.ToString("F4", CultureInfo.InvariantCulture), RateFormatter.FormatRaw(value, 4));
    }

    [Theory]
    [MemberData(nameof(NormalValues))]
    public void FormatRawTrimmed_NormalValues_MatchOptionalDecimalsFormat(double value)
    {
        Assert.Equal(value.ToString("0.####", CultureInfo.InvariantCulture), RateFormatter.FormatRawTrimmed(value, 4));
    }

    [Fact]
    public void Format_LargeValue_KeepsFullPrecision()
    {
        // Le double le plus proche de 98765432109876.54 vaut ...876.546875 : N2/F2 arrondissent à .55.
        // L'important : les 16 chiffres sont conservés (un format personnalisé tronquerait à 15).
        Assert.Equal("98 765 432 109 876.55",RateFormatter.Format(98765432109876.54, 2, DisplayFormat));
        Assert.Equal("98765432109876.55", RateFormatter.FormatRaw(98765432109876.54, 2));
    }

    [Fact]
    public void Format_OneIranianRialInEuro_IsNotDisplayedAsZero()
    {
        const double oneIrrInEur = 0.0000213;

        string display = RateFormatter.Format(oneIrrInEur, 4, DisplayFormat);
        string raw = RateFormatter.FormatRaw(oneIrrInEur, 4);
        string trimmed = RateFormatter.FormatRawTrimmed(oneIrrInEur, 4);

        Assert.NotEqual("0.0000", display);
        Assert.Equal("0.0000213", display);
        Assert.Equal("0.0000213", raw);
        Assert.Equal("0.0000213", trimmed);
    }

    [Theory]
    [InlineData(0.012345678, 4, "0.01235")]
    [InlineData(0.012345678, 2, "0.01235")]
    [InlineData(0.000987654, 4, "0.0009877")]
    [InlineData(0.000123456, 2, "0.0001235")]
    [InlineData(0.5, 4, "0.5000")]
    [InlineData(0.5, 2, "0.50")]
    [InlineData(-0.000123456, 4, "-0.0001235")]
    public void FormatRaw_SmallValues_ShowAboutFourSignificantDigits(double value, int minDecimals, string expected)
    {
        Assert.Equal(expected, RateFormatter.FormatRaw(value, minDecimals));
    }

    [Theory]
    [InlineData(0.00002134)]
    [InlineData(0.000987654)]
    [InlineData(0.012345678)]
    [InlineData(0.1234567)]
    public void Format_SmallValues_HaveFourSignificantDigits(double value)
    {
        string formatted = RateFormatter.Format(value, 2, DisplayFormat);

        string digits = formatted.Replace("0.", string.Empty, StringComparison.Ordinal).TrimStart('0');
        Assert.Equal(RateFormatter.SignificantDigits, digits.Length);
    }

    [Theory]
    [InlineData(0.5, 2, 4)]
    [InlineData(0.0000213, 4, 8)]
    [InlineData(5, 2, 2)]
    [InlineData(0, 4, 4)]
    [InlineData(double.NaN, 2, 2)]
    [InlineData(1e-30, 2, 15)]
    public void GetDecimals_ReturnsExpectedDecimals(double value, int minDecimals, int expected)
    {
        Assert.Equal(expected, RateFormatter.GetDecimals(value, minDecimals));
    }
}
