using xRate.Presentation.Launch;

namespace xRate.Presentation.Tests.Launch;

public class ActivationParserTests
{
    [Theory]
    [InlineData("xrate://pair?base=EUR&quote=USD", "EUR", "USD")]
    [InlineData("xrate://pair?base=eur&quote=usd", "EUR", "USD")]
    [InlineData("XRATE://PAIR?BASE=EUR&QUOTE=USD", "EUR", "USD")]
    [InlineData("xrate://pair/?quote=JPY&base=GBP", "GBP", "JPY")]
    [InlineData("xrate://pair?base=EUR&quote=USD&extra=1", "EUR", "USD")]
    [InlineData("xrate://pair?base=%20EUR%20&quote=USD", "EUR", "USD")]
    [InlineData("xrate:pair?base=EUR&quote=USD", "EUR", "USD")]
    public void FromProtocol_Pair(string uri, string @base, string quote)
    {
        var request = ActivationParser.FromProtocol(new Uri(uri));

        Assert.True(request.HasPair);
        Assert.Equal(@base, request.Base);
        Assert.Equal(quote, request.Quote);
    }

    [Theory]
    [InlineData("xrate://open")]
    [InlineData("xrate://pair")]
    [InlineData("xrate://pair?base=EUR")]
    [InlineData("xrate://pair?base=EUR&quote=EUR")]
    [InlineData("xrate://pair?base=EUROPE&quote=USD")]
    [InlineData("xrate://other?base=EUR&quote=USD")]
    [InlineData("https://pair?base=EUR&quote=USD")]
    [InlineData("xrate://pair?base&quote=USD")]
    public void FromProtocol_NoPair_IsNone(string uri) =>
        Assert.Equal(ActivationRequest.None, ActivationParser.FromProtocol(new Uri(uri)));

    [Fact]
    public void FromProtocol_Null_IsNone() =>
        Assert.Equal(ActivationRequest.None, ActivationParser.FromProtocol(null));

    [Fact]
    public void FromNotification_OpenPair()
    {
        var request = ActivationParser.FromNotification(new Dictionary<string, string>
        {
            ["action"] = "openPair", ["base"] = "eur", ["quote"] = "USD"
        });

        Assert.Equal(new ActivationRequest("EUR", "USD"), request);
    }

    [Fact]
    public void FromNotification_KeysCaseInsensitive()
    {
        var request = ActivationParser.FromNotification(new Dictionary<string, string>
        {
            ["Action"] = "OPENPAIR", ["Base"] = "GBP", ["QUOTE"] = "JPY"
        });

        Assert.Equal(new ActivationRequest("GBP", "JPY"), request);
    }

    [Fact]
    public void FromNotification_OtherAction_IsNone() =>
        Assert.Equal(ActivationRequest.None, ActivationParser.FromNotification(new Dictionary<string, string>
        {
            ["action"] = "dismiss", ["base"] = "EUR", ["quote"] = "USD"
        }));

    [Fact]
    public void FromNotification_NullEmptyOrInvalid_IsNone()
    {
        Assert.Equal(ActivationRequest.None, ActivationParser.FromNotification(null));
        Assert.Equal(ActivationRequest.None, ActivationParser.FromNotification(new Dictionary<string, string>()));
        Assert.Equal(ActivationRequest.None, ActivationParser.FromNotification(new Dictionary<string, string>
        {
            ["action"] = "openPair", ["base"] = "EUR"
        }));
        Assert.Equal(ActivationRequest.None, ActivationParser.FromNotification(new Dictionary<string, string>
        {
            ["action"] = "openPair", ["base"] = "EUR", ["quote"] = "eur"
        }));
    }

    [Fact]
    public void ToProtocolUri_Pair()
    {
        var uri = ActivationParser.ToProtocolUri(new ActivationRequest("eur", "usd"));

        Assert.Equal("xrate://pair?base=EUR&quote=USD", uri.OriginalString);
    }

    [Fact]
    public void ToProtocolUri_NoPair_OpensApp()
    {
        var uri = ActivationParser.ToProtocolUri(ActivationRequest.None);

        Assert.Equal("xrate://open", uri.OriginalString);
        Assert.Equal(ActivationRequest.None, ActivationParser.FromProtocol(uri));
    }

    [Theory]
    [InlineData("EUR", "USD")]
    [InlineData("GBP", "JPY")]
    [InlineData("BTC", "EUR")]
    [InlineData("usd", "chf")]
    public void ProtocolRoundTrip(string @base, string quote)
    {
        var request = new ActivationRequest(@base, quote);

        var back = ActivationParser.FromProtocol(ActivationParser.ToProtocolUri(request));

        Assert.Equal(new ActivationRequest(@base.ToUpperInvariant(), quote.ToUpperInvariant()), back);
    }

    [Fact]
    public void NotificationRoundTrip()
    {
        var request = new ActivationRequest("EUR", "USD");

        var arguments = ActivationParser.ToNotificationArguments(request);

        Assert.Equal("openPair", arguments["action"]);
        Assert.Equal(request, ActivationParser.FromNotification(arguments));
    }

    [Fact]
    public void ToNotificationArguments_NoPair_ActionOnly()
    {
        var arguments = ActivationParser.ToNotificationArguments(ActivationRequest.None);

        Assert.Single(arguments);
        Assert.Equal(ActivationRequest.None, ActivationParser.FromNotification(arguments));
    }
}
