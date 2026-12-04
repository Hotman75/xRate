using System.Globalization;
using System.Text;
using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Widgets;

namespace xRate.Core.Tests.Widgets;

public class SparklineSvgTests
{
    [Fact]
    public void Build_ThreeValues_ExactSvg()
    {
        string svg = SparklineSvg.Build([1.0, 2.0, 1.5], "#4CA8FF");

        Assert.Equal(
            "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"64\" height=\"24\" viewBox=\"0 0 64 24\">" +
            "<polygon fill=\"#4CA8FF\" fill-opacity=\"0.16\" stroke=\"none\" points=\"2.5,24 2.5,21.5 32,2.5 61.5,12 61.5,24\"/>" +
            "<polyline fill=\"none\" stroke=\"#4CA8FF\" stroke-width=\"1.6\" stroke-linecap=\"round\" stroke-linejoin=\"round\" points=\"2.5,21.5 32,2.5 61.5,12\"/>" +
            "<circle cx=\"61.5\" cy=\"12\" r=\"2\" fill=\"#4CA8FF\"/></svg>",
            svg);
    }

    [Fact]
    public void Build_WithoutFillAndDot_OnlyPolyline()
    {
        string svg = SparklineSvg.Build([1.0, 1.0], "#000", fill: false, dot: false);

        Assert.DoesNotContain("<polygon", svg);
        Assert.DoesNotContain("<circle", svg);
        Assert.Contains("points=\"2.5,21.5 61.5,21.5\"", svg);   // flat series: at the bottom, no division by zero
    }

    [Fact]
    public void Build_UsesInvariantNumbers_WhateverTheCulture()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            Assert.Contains("points=\"2.5,21.5 32,2.5 61.5,12\"", SparklineSvg.Build([1.0, 2.0, 1.5], "#4CA8FF"));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Build_LessThanTwoValues_Throws()
    {
        Assert.Throws<ArgumentException>(() => SparklineSvg.Build([1.0], "#000"));
    }

    [Fact]
    public void DataUriOf_Series_Base64OfSvg()
    {
        var series = Series(1.0, double.NaN, 2.0, 1.5);   // the invalid point is ignored

        string uri = SparklineSvg.DataUriOf(series, "#4CA8FF");

        Assert.StartsWith("data:image/svg+xml;base64,", uri);
        string svg = Encoding.UTF8.GetString(Convert.FromBase64String(uri["data:image/svg+xml;base64,".Length..]));
        Assert.Equal(SparklineSvg.Build([1.0, 2.0, 1.5], "#4CA8FF"), svg);
    }

    [Fact]
    public void DataUriOf_NullOrTooShort_Empty()
    {
        Assert.Equal(string.Empty, SparklineSvg.DataUriOf(null, "#000"));
        Assert.Equal(string.Empty, SparklineSvg.DataUriOf(Series(1.0), "#000"));
        Assert.Equal(string.Empty, SparklineSvg.DataUriOf(Series(1.0, -2.0), "#000"));
    }

    [Theory]
    [InlineData("\"/><script>alert(1)</script><x a=\"")]
    [InlineData("#000")]
    [InlineData("#12345G")]
    [InlineData("red")]
    [InlineData("#4CA8FF ")]
    public void Build_InvalidColor_FallsBackToBrandColor(string color)
    {
        string svg = SparklineSvg.Build([1.0, 2.0], color);

        Assert.DoesNotContain(color, svg);
        Assert.Contains($"stroke=\"{SparklineSvg.BrandColor}\"", svg);
    }

    [Fact]
    public void Build_ValidColor_IsKept()
    {
        Assert.Contains("stroke=\"#a1B2c3\"", SparklineSvg.Build([1.0, 2.0], "#a1B2c3"));
    }

    [Fact]
    public void ToUtf8DataUri_EscapesSvg()
    {
        Assert.Equal("data:image/svg+xml;utf8,%3Csvg%2F%3E", SparklineSvg.ToUtf8DataUri("<svg/>"));
    }

    private static RateSeries Series(params double[] values)
    {
        var start = new DateOnly(2026, 11, 22);
        return new RateSeries(CurrencyCode.Parse("EUR"), CurrencyCode.Parse("USD"),
            [.. values.Select((v, i) => new RatePoint(start.AddDays(i), v))], IsStale: false);
    }
}
