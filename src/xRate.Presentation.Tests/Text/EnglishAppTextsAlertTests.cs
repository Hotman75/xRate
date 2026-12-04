using xRate.Presentation.Text;

namespace xRate.Presentation.Tests.Text;

/// <summary>Phase 6 texts (rate alerts, notifications, widget).</summary>
public class EnglishAppTextsAlertTests
{
    private readonly EnglishAppTexts _texts = EnglishAppTexts.Instance;

    [Fact]
    public void AlertEditorTexts_MatchSpecification()
    {
        Assert.Equal("Alert for EUR to USD", _texts.AlertEditorTitle("EUR", "USD"));
        Assert.Equal("EUR/USD above 1.1000", _texts.AlertSummaryAbove("EUR/USD", "1.1000"));
        Assert.Equal("EUR/USD below 1.1000", _texts.AlertSummaryBelow("EUR/USD", "1.1000"));
        Assert.Equal("Current rate: 1 EUR = 1.1012 USD", _texts.AlertCurrentRate("EUR", "1.1012", "USD"));
        Assert.Contains("already above", _texts.AlertHintAlreadyAbove);
        Assert.Contains("already below", _texts.AlertHintAlreadyBelow);
        Assert.Equal("Enter a rate greater than 0", _texts.AlertErrorThreshold);
        Assert.Equal("You can have up to 50 alerts", _texts.AlertErrorTooMany);
        Assert.Equal("Choose two different currencies", _texts.AlertErrorSameCurrency);
        Assert.Equal("Couldn't save the alert", _texts.AlertErrorSaveFailed);
    }

    [Fact]
    public void AlertListTexts_MatchSpecification()
    {
        Assert.Equal("Active", _texts.AlertStatusActive);
        Assert.Equal("Off", _texts.AlertStatusOff);
        Assert.Equal("Reached on Dec 1", _texts.AlertStatusReached("Dec 1"));
        Assert.Equal("Alert saved", _texts.AlertSaved);
        Assert.Equal("Alert deleted", _texts.AlertDeleted);
        Assert.False(string.IsNullOrWhiteSpace(_texts.AlertsBackgroundOff));
        Assert.False(string.IsNullOrWhiteSpace(_texts.AlertsNotificationsOff));
        Assert.Equal("EUR/USD above 1.1000, Active", _texts.AlertItemName("EUR/USD above 1.1000", "Active"));
        Assert.Equal("Edit alert EUR/USD above 1.1000", _texts.AlertEditName("EUR/USD above 1.1000"));
        Assert.Equal("Delete alert EUR/USD above 1.1000", _texts.AlertDeleteName("EUR/USD above 1.1000"));
        Assert.Equal("Turn on alert EUR/USD above 1.1000", _texts.AlertToggleName("EUR/USD above 1.1000"));
    }

    [Fact]
    public void NotificationTexts_MatchSpecification()
    {
        Assert.Equal("EUR/USD is above 1.1000", _texts.AlertToastTitleAbove("EUR/USD", "1.1000"));
        Assert.Equal("EUR/USD is below 1.1000", _texts.AlertToastTitleBelow("EUR/USD", "1.1000"));
        Assert.Equal("1 EUR = 1.1012 USD", _texts.AlertToastBody("EUR", "1.1012", "USD"));
        Assert.Equal("1 rate alert reached", _texts.AlertToastSummary(1));
        Assert.Equal("4 rate alerts reached", _texts.AlertToastSummary(4));
    }

    [Fact]
    public void WidgetTexts_MatchCoreDefaults()
    {
        var defaults = new xRate.Core.Widgets.WidgetCardInput(
            xRate.Core.Widgets.WidgetSize.Small, xRate.Core.Currencies.CurrencyCode.Parse("EUR"), 1, [], null, null, null, DateTime.UtcNow);

        Assert.Equal(defaults.EqualsText, _texts.WidgetEquals);
        Assert.Equal(defaults.EmptyText, _texts.WidgetEmpty);
        Assert.Equal("Refresh", _texts.WidgetRefresh);
    }
}
