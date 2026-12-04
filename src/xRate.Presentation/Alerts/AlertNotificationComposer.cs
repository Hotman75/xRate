using System.Globalization;
using xRate.Core.Alerts;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Formatting;
using xRate.Presentation.Launch;

namespace xRate.Presentation.Alerts;

/// <summary>
/// Text of the rate alert notifications: "EUR/USD is above 1.1000" / "1 EUR = 1.1012 USD",
/// tagged with the alert Id (a new notification of the same alert replaces the old one), click → the pair.
/// </summary>
public sealed class AlertNotificationComposer
{
    /// <summary>Tag of the summary notification ("5 rate alerts reached"): a new summary replaces the old one.</summary>
    public const string SummaryTag = "xrate-alerts-summary";

    private readonly IAppTexts _texts;

    public AlertNotificationComposer(IAppTexts texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        _texts = texts;
    }

    /// <summary>Notification of one triggered alert, numbers formatted for <paramref name="culture"/>.</summary>
    public AlertNotification Compose(AlertHit hit, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(hit);
        ArgumentNullException.ThrowIfNull(culture);

        var alert = hit.Alert;
        string pair = Pair(alert.Base, alert.Quote);
        string threshold = AmountFormatter.FormatRate(alert.Threshold, culture);
        string title = alert.Direction == AlertDirection.Below
            ? _texts.AlertToastTitleBelow(pair, threshold)
            : _texts.AlertToastTitleAbove(pair, threshold);
        string body = _texts.AlertToastBody(alert.Base, AmountFormatter.FormatRate(hit.Rate, culture), alert.Quote);

        return new AlertNotification(title, body, TagOf(alert.Id), new ActivationRequest(alert.Base, alert.Quote));
    }

    /// <summary>Summary notification ("N rate alerts reached"), no body, click → main window only.</summary>
    public AlertNotification Summary(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        return new AlertNotification(_texts.AlertToastSummary(count), string.Empty, SummaryTag, ActivationRequest.None);
    }

    /// <summary>Notification tag of the alert <paramref name="id"/>.</summary>
    public static string TagOf(Guid id) => id.ToString("D", CultureInfo.InvariantCulture);

    /// <summary>"EUR/USD".</summary>
    internal static string Pair(string @base, string quote) => $"{@base}/{quote}";
}
