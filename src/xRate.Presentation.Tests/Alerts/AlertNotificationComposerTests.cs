using System.Globalization;
using xRate.Core.Alerts;
using xRate.Presentation.Alerts;
using xRate.Presentation.Launch;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;

namespace xRate.Presentation.Tests.Alerts;

public class AlertNotificationComposerTests
{
    private readonly AlertNotificationComposer _composer = new(EnglishAppTexts.Instance);

    [Fact]
    public void Compose_Above()
    {
        var hit = TestAlerts.Hit("USD", 1.1012, AlertDirection.Above, 1.1);

        var n = _composer.Compose(hit, CultureInfo.InvariantCulture);

        Assert.Equal("EUR/USD is above 1.1000", n.Title);
        Assert.Equal("1 EUR = 1.1012 USD", n.Body);
        Assert.Equal(hit.Alert.Id.ToString(), n.Tag);
        Assert.Equal(new ActivationRequest("EUR", "USD"), n.Target);
    }

    [Fact]
    public void Compose_Below_CultureFormatted()
    {
        var hit = TestAlerts.Hit("GBP", 0.8432, AlertDirection.Below, 0.845);

        var n = _composer.Compose(hit, CultureInfo.GetCultureInfo("fr-FR"));

        Assert.Equal("EUR/GBP is below 0,8450", n.Title);
        Assert.Equal("1 EUR = 0,8432 GBP", n.Body);
    }

    [Fact]
    public void Summary_CountAndFixedTag()
    {
        var n = _composer.Summary(2);

        Assert.Equal("2 rate alerts reached", n.Title);
        Assert.Equal(AlertNotificationComposer.SummaryTag, n.Tag);
        Assert.False(n.Target.HasPair);
    }

    [Fact]
    public void Summary_Zero_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => _composer.Summary(0));
}
