using System.Globalization;
using xRate.Presentation.Launch;

namespace xRate.Presentation.Tests.Launch;

/// <summary><c>xrate://alert?from=EUR&amp;to=USD&amp;rate=1.08</c>.</summary>
public class ActivationParserAlertTests
{
    private static ActivationRequest Parse(string uri) => ActivationParser.FromProtocol(new Uri(uri));

    [Theory]
    [InlineData("xrate://alert?from=EUR&to=USD&rate=1.08", "EUR", "USD", 1.08)]
    [InlineData("xrate://alert?from=eur&to=usd&rate=1.08", "EUR", "USD", 1.08)]
    [InlineData("XRATE://ALERT?FROM=EUR&TO=USD&RATE=1.08", "EUR", "USD", 1.08)]
    [InlineData("xrate://alert/?to=JPY&from=GBP&rate=190", "GBP", "JPY", 190.0)]
    [InlineData("xrate:alert?from=EUR&to=USD&rate=0.5", "EUR", "USD", 0.5)]
    [InlineData("xrate://alert?from=EUR&to=USD&rate=.5", "EUR", "USD", 0.5)]
    [InlineData("xrate://alert?from=EUR&to=USD&rate=1.0000001", "EUR", "USD", 1.0000001)]
    [InlineData("xrate://alert?from=%20EUR%20&to=USD&rate=%201.08%20", "EUR", "USD", 1.08)]
    public void Alert_WithRate(string uri, string from, string to, double rate)
    {
        var request = Parse(uri);

        Assert.True(request.CreateAlert);
        Assert.True(request.HasPair);
        Assert.Equal(from, request.Base);
        Assert.Equal(to, request.Quote);
        Assert.Equal(rate, request.AlertRate);
    }

    [Theory]
    [InlineData("xrate://alert?from=EUR&to=USD")]
    [InlineData("xrate://alert?to=USD&from=EUR")]
    public void Alert_RateIsOptional(string uri)
    {
        var request = Parse(uri);

        Assert.True(request.CreateAlert);
        Assert.Equal(new ActivationRequest("EUR", "USD") { CreateAlert = true }, request);
        Assert.Null(request.AlertRate);
    }

    [Theory]
    [InlineData("xrate://alert?from=EUR&to=USD&rate=1.08&utm_source=mail&foo")]
    [InlineData("xrate://alert?utm=1&from=EUR&base=CHF&quote=CAD&to=USD&rate=1.08")]
    [InlineData("xrate://alert?from=EUR&to=USD&rate=1.08#fragment")]
    public void Alert_UnknownParametersIgnored(string uri) =>
        Assert.Equal(new ActivationRequest("EUR", "USD") { CreateAlert = true, AlertRate = 1.08 }, Parse(uri));

    [Fact]
    public void Alert_FirstOccurrenceWins() =>
        Assert.Equal(
            new ActivationRequest("EUR", "USD") { CreateAlert = true, AlertRate = 1.08 },
            Parse("xrate://alert?from=EUR&from=GBP&to=USD&to=JPY&rate=1.08&rate=2"));

    [Theory]
    // Codes: missing, invalid, the same twice, or given with the keys of xrate://pair.
    [InlineData("xrate://alert")]
    [InlineData("xrate://alert?from=EUR")]
    [InlineData("xrate://alert?to=USD&rate=1.08")]
    [InlineData("xrate://alert?from=EUR&to=EUR&rate=1")]
    [InlineData("xrate://alert?from=EUROPE&to=USD")]
    [InlineData("xrate://alert?from=E1R&to=USD")]
    [InlineData("xrate://alert?from=&to=USD")]
    [InlineData("xrate://alert?base=EUR&quote=USD")]
    // Rate given but not a plain invariant positive decimal.
    [InlineData("xrate://alert?from=EUR&to=USD&rate=")]
    [InlineData("xrate://alert?from=EUR&to=USD&rate=1,08")]
    [InlineData("xrate://alert?from=EUR&to=USD&rate=1,000.5")]
    [InlineData("xrate://alert?from=EUR&to=USD&rate=-1.08")]
    [InlineData("xrate://alert?from=EUR&to=USD&rate=%2B1.08")]
    [InlineData("xrate://alert?from=EUR&to=USD&rate=+1.08")]
    [InlineData("xrate://alert?from=EUR&to=USD&rate=1.08+")]    [InlineData("xrate://alert?from=EUR&to=USD&rate=1e3")]
    [InlineData("xrate://alert?from=EUR&to=USD&rate=0")]
    [InlineData("xrate://alert?from=EUR&to=USD&rate=0.0")]
    [InlineData("xrate://alert?from=EUR&to=USD&rate=NaN")]
    [InlineData("xrate://alert?from=EUR&to=USD&rate=Infinity")]
    [InlineData("xrate://alert?from=EUR&to=USD&rate=0x10")]
    [InlineData("xrate://alert?from=EUR&to=USD&rate=1.08abc")]
    [InlineData("xrate://alert?from=EUR&to=USD&rate=1.0.8")]
    [InlineData("xrate://alert?from=EUR&to=USD&rate=1%E2%80%AF000")]
    [InlineData("xrate://alert?from=EUR&to=USD&rate=1%20000")]
    // Other scheme or target.
    [InlineData("https://alert?from=EUR&to=USD")]
    [InlineData("xrate://alerts?from=EUR&to=USD")]
    public void Alert_Invalid_IsNone(string uri) => Assert.Equal(ActivationRequest.None, Parse(uri));

    [Fact]
    public void Alert_HugeRate_OutOfRange_IsNone() =>
        Assert.Equal(ActivationRequest.None, Parse("xrate://alert?from=EUR&to=USD&rate=1" + new string('0', 400)));

    [Theory]
    [InlineData("fr-FR")]
    [InlineData("de-DE")]
    public void Alert_RateParsedInvariant_WhateverTheCulture(string culture)
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        try
        {
            Assert.Equal(1.08, Parse("xrate://alert?from=EUR&to=USD&rate=1.08").AlertRate);
            Assert.Equal(ActivationRequest.None, Parse("xrate://alert?from=EUR&to=USD&rate=1,08"));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Theory]
    [InlineData("xrate://pair?base=EUR&quote=USD")]
    [InlineData("xrate://pair?base=EUR&quote=USD&rate=1.08")]
    public void Pair_IsNotAnAlert(string uri)
    {
        var request = Parse(uri);

        Assert.False(request.CreateAlert);
        Assert.Null(request.AlertRate);
        Assert.Equal(new ActivationRequest("EUR", "USD"), request);
    }

    [Fact]
    public void Notification_IsNotAnAlert() =>
        Assert.False(ActivationParser.FromNotification(new Dictionary<string, string>
        {
            ["action"] = "openPair", ["base"] = "EUR", ["quote"] = "USD"
        }).CreateAlert);

    [Fact]
    public void ToProtocolUri_DropsTheAlert() =>
        Assert.Equal(
            "xrate://pair?base=EUR&quote=USD",
            ActivationParser.ToProtocolUri(new ActivationRequest("EUR", "USD") { CreateAlert = true, AlertRate = 1.08 }).OriginalString);
}
