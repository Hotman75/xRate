using System.Globalization;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.Tests.Formatting;

/// <summary>
/// Phase 8 (8.4): numbers typed in the <c>NumberBox</c> of the app (custom rate, fee) in the culture of the numbers,
/// corpus of PHASE8.md §6 (10 cultures: decimal and group separators, narrow no-break space, fullwidth digits,
/// round trips with <see cref="AmountFormatter"/>).
/// </summary>
[Trait("Localization", "true")]
public class CultureNumberTextTests
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    private static CultureInfo C(string name) => CultureInfo.GetCultureInfo(name);

    public static TheoryData<string> Cultures =>
    [
        "en-US", "fr-FR", "de-DE", "es-ES", "pt-BR", "ja-JP", "zh-CN", "fr-CH", "de-CH", "en-IN",
    ];

    public static TheoryData<string, double> RoundTripCorpus()
    {
        double[] values = [0.9241, 1.0969, 1234.56, 0.00002134, -2.5, 25, 1234567.891, 100, 0.1, 99999.99];
        var data = new TheoryData<string, double>();
        foreach (string culture in Cultures)
        {
            foreach (double value in values) data.Add(culture, value);
        }
        return data;
    }

    // ---------- Separators ----------

    [Theory]
    [MemberData(nameof(Cultures))]
    public void Parse_DecimalSeparatorOfTheCulture(string name)
    {
        var culture = C(name);
        string text = "1" + culture.NumberFormat.NumberDecimalSeparator + "5";

        Assert.Equal(1.5, CultureNumberText.Parse(text, culture));
    }

    [Theory]
    [MemberData(nameof(Cultures))]
    public void Parse_CommaOrDot_AloneAndNotAGroup_IsDecimal(string name)
    {
        var culture = C(name);

        Assert.Equal(1.5, CultureNumberText.Parse("1,5", culture));
        Assert.Equal(1.5, CultureNumberText.Parse("1.5", culture));
    }

    [Theory]
    [MemberData(nameof(Cultures))]
    public void Parse_GroupSeparatorOfTheCulture(string name)
    {
        var culture = C(name);
        var format = culture.NumberFormat;
        string text = "1" + format.NumberGroupSeparator + "234" + format.NumberDecimalSeparator + "56";

        Assert.Equal(1234.56, CultureNumberText.Parse(text, culture));
    }

    [Theory]
    [MemberData(nameof(Cultures))]
    public void Parse_NarrowNoBreakSpaceGroups_InEveryCulture(string name)
    {
        var culture = C(name);
        string text = "1 234" + culture.NumberFormat.NumberDecimalSeparator + "56";

        Assert.Equal(1234.56, CultureNumberText.Parse(text, culture));
        Assert.Equal(1234567d, CultureNumberText.Parse("1 234 567", culture));
    }

    [Theory]
    [MemberData(nameof(Cultures))]
    public void Parse_FullwidthDigitsAndSeparators(string name)
    {
        var culture = C(name);

        Assert.Equal(1234.56, CultureNumberText.Parse("１，２３４．５６", culture));
        Assert.Equal(1.5, CultureNumberText.Parse("１．５", culture));
        Assert.Equal(42d, CultureNumberText.Parse("４２", culture));
    }

    [Fact]
    public void Parse_French_CommaAndDot_BothReadOnePointFive()
    {
        var fr = C("fr-FR");

        Assert.Equal(1.5, CultureNumberText.Parse("1,5", fr));
        Assert.Equal(1.5, CultureNumberText.Parse("1.5", fr));
        Assert.Equal(1234.56, CultureNumberText.Parse("1 234,56", fr));       // plain space
        Assert.Equal(1234.56, CultureNumberText.Parse("1 234,56", fr));  // no-break space
        Assert.Equal(0.9241, CultureNumberText.Parse("0,9241", fr));
        Assert.Equal(-2.5, CultureNumberText.Parse("-2,5", fr));
    }

    [Theory]
    [InlineData("en-US", "1,234", 1234)]       // documented rule of NumberNormalizer (unchanged)
    [InlineData("fr-FR", "1,234", 1.234)]
    [InlineData("de-DE", "1.234", 1234)]
    [InlineData("de-CH", "1'234.5", 1234.5)]
    [InlineData("en-IN", "12,34,567.89", 1234567.89)]
    [InlineData("pt-BR", "1.234,56", 1234.56)]
    public void Parse_FollowsTheTolerantReader(string name, string text, double expected) =>
        Assert.Equal(expected, CultureNumberText.Parse(text, C(name)));

    [Theory]
    [InlineData("2+0,5", 2.5)]
    [InlineData("10/4", 2.5)]
    public void Parse_SimpleExpression_LikeARowAmount(string text, double expected) =>
        Assert.Equal(expected, CultureNumberText.Parse(text, C("fr-FR")));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("1,2,3,4")]
    [InlineData("10/0")]
    public void Parse_EmptyOrInvalid_ReturnsNull(string? text) =>
        Assert.Null(CultureNumberText.Parse(text, C("en-US")));

    // ---------- Format ----------

    [Theory]
    [InlineData("en-US", 0.9241, "0.9241")]
    [InlineData("fr-FR", 0.9241, "0,9241")]          // no 0.001 rounding (probe T0.c)
    [InlineData("fr-FR", 1234.5, "1234,5")]          // no grouping in an edit box
    [InlineData("de-DE", -2.5, "-2,5")]
    [InlineData("en-US", 0.00002134, "0.00002134")]  // fixed notation
    [InlineData("en-US", 0.0000001, "0.0000001")]
    [InlineData("en-US", 25, "25")]
    [InlineData("en-US", 1.0821256780074558, "1.082125678")] // 10 significant digits
    public void Format_EditableText(string name, double value, string expected) =>
        Assert.Equal(expected, CultureNumberText.Format(value, C(name)));

    [Fact]
    public void Format_NotFinite_IsEmpty()
    {
        Assert.Equal(string.Empty, CultureNumberText.Format(double.NaN, C("en-US")));
        Assert.Equal(string.Empty, CultureNumberText.Format(double.PositiveInfinity, C("en-US")));
    }

    [Fact]
    public void Format_NegativeZero_IsZero() =>
        Assert.Equal("0", CultureNumberText.Format(-0d, C("fr-FR")));

    [Theory]
    [InlineData("en-US", -12L, "-12")]
    [InlineData("fr-FR", 1234L, "1234")]
    public void FormatInteger_WithoutGrouping(string name, long value, string expected) =>
        Assert.Equal(expected, CultureNumberText.FormatInteger(value, C(name)));

    [Fact]
    public void Format_KeepsAtLeastTheDisplayedRatePrecision()
    {
        var fr = C("fr-FR");
        foreach (double rate in new[] { 0.9241, 1.0969, 0.00002134, 157.4321 })
        {
            double displayed = double.Parse(AmountFormatter.FormatRatePlain(rate, Invariant)!, Invariant);
            Assert.Equal(displayed, CultureNumberText.Parse(CultureNumberText.Format(displayed, fr), fr));
        }
    }

    // ---------- Round trips ----------

    [Theory]
    [MemberData(nameof(RoundTripCorpus))]
    public void RoundTrip_ParseOfFormat_IsTheSameValue(string name, double value)
    {
        var culture = C(name);

        Assert.Equal(value, CultureNumberText.Parse(CultureNumberText.Format(value, culture), culture));
    }

    [Theory]
    [MemberData(nameof(RoundTripCorpus))]
    public void RoundTrip_DisplayedAmount_PastedBack_ReadsTheDisplayedValue(string name, double value)
    {
        var culture = C(name);
        double displayed = double.Parse(AmountFormatter.FormatPlain(value, Invariant)!, Invariant);

        Assert.Equal(displayed, CultureNumberText.Parse(AmountFormatter.Format(value, culture), culture));
    }

    [Theory]
    [MemberData(nameof(RoundTripCorpus))]
    public void RoundTrip_FormatPlain(string name, double value)
    {
        var culture = C(name);
        double displayed = double.Parse(AmountFormatter.FormatPlain(value, Invariant)!, Invariant);

        Assert.Equal(displayed, CultureNumberText.Parse(AmountFormatter.FormatPlain(value, culture), culture));
    }

    [Theory]
    [MemberData(nameof(RoundTripCorpus))]
    public void RoundTrip_FormatEditable(string name, double value)
    {
        var culture = C(name);
        double displayed = double.Parse(AmountFormatter.FormatEditable(value, Invariant), Invariant);

        Assert.Equal(displayed, CultureNumberText.Parse(AmountFormatter.FormatEditable(value, culture), culture));
    }

    [Theory]
    [MemberData(nameof(RoundTripCorpus))]
    public void RoundTrip_FormatRate(string name, double value)
    {
        var culture = C(name);
        double displayed = double.Parse(AmountFormatter.FormatRatePlain(value, Invariant)!, Invariant);

        Assert.Equal(displayed, CultureNumberText.Parse(AmountFormatter.FormatRate(value, culture), culture));
    }
}
