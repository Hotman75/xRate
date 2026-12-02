using xRate.Core.Alerts;

namespace xRate.Presentation.Text.Resources;

/// <summary>Rate alerts: editor, list and notifications (phase 6).</summary>
public sealed partial class ResourceAppTexts
{
    public string AlertEditorTitle(string baseCode, string quoteCode) =>
        Text.Format(nameof(AlertEditorTitle), () => _english.AlertEditorTitle(baseCode, quoteCode), baseCode, quoteCode);

    public string AlertSummaryAbove(string pair, string threshold) =>
        Text.Format(nameof(AlertSummaryAbove), () => _english.AlertSummaryAbove(pair, threshold), pair, threshold);

    public string AlertSummaryBelow(string pair, string threshold) =>
        Text.Format(nameof(AlertSummaryBelow), () => _english.AlertSummaryBelow(pair, threshold), pair, threshold);

    public string AlertCurrentRate(string baseCode, string rate, string quoteCode) =>
        Text.Format(nameof(AlertCurrentRate), () => _english.AlertCurrentRate(baseCode, rate, quoteCode), baseCode, rate, quoteCode);

    public string AlertHintAlreadyAbove => Text.Get(nameof(AlertHintAlreadyAbove), _english.AlertHintAlreadyAbove);

    public string AlertHintAlreadyBelow => Text.Get(nameof(AlertHintAlreadyBelow), _english.AlertHintAlreadyBelow);

    public string AlertStatusActive => Text.Get(nameof(AlertStatusActive), _english.AlertStatusActive);

    public string AlertStatusOff => Text.Get(nameof(AlertStatusOff), _english.AlertStatusOff);

    public string AlertStatusReached(string reachedOn) =>
        Text.Format(nameof(AlertStatusReached), () => _english.AlertStatusReached(reachedOn), reachedOn);

    public string AlertErrorThreshold => Text.Get(nameof(AlertErrorThreshold), _english.AlertErrorThreshold);

    public string AlertErrorTooMany =>
        Text.Format(nameof(AlertErrorTooMany), () => _english.AlertErrorTooMany, Number(AlertValidator.MaxAlerts));

    public string AlertErrorSameCurrency => Text.Get(nameof(AlertErrorSameCurrency), _english.AlertErrorSameCurrency);

    public string AlertErrorSaveFailed => Text.Get(nameof(AlertErrorSaveFailed), _english.AlertErrorSaveFailed);

    public string AlertSaved => Text.Get(nameof(AlertSaved), _english.AlertSaved);

    public string AlertDeleted => Text.Get(nameof(AlertDeleted), _english.AlertDeleted);

    public string AlertsBackgroundOff => Text.Get(nameof(AlertsBackgroundOff), _english.AlertsBackgroundOff);

    public string AlertsNotificationsOff => Text.Get(nameof(AlertsNotificationsOff), _english.AlertsNotificationsOff);

    public string AlertItemName(string summary, string status) =>
        Text.Format(nameof(AlertItemName), () => _english.AlertItemName(summary, status), summary, status);

    public string AlertEditName(string summary) =>
        Text.Format(nameof(AlertEditName), () => _english.AlertEditName(summary), summary);

    public string AlertDeleteName(string summary) =>
        Text.Format(nameof(AlertDeleteName), () => _english.AlertDeleteName(summary), summary);

    public string AlertToggleName(string summary) =>
        Text.Format(nameof(AlertToggleName), () => _english.AlertToggleName(summary), summary);

    public string AlertToastTitleAbove(string pair, string threshold) =>
        Text.Format(nameof(AlertToastTitleAbove), () => _english.AlertToastTitleAbove(pair, threshold), pair, threshold);

    public string AlertToastTitleBelow(string pair, string threshold) =>
        Text.Format(nameof(AlertToastTitleBelow), () => _english.AlertToastTitleBelow(pair, threshold), pair, threshold);

    public string AlertToastBody(string baseCode, string rate, string quoteCode) =>
        Text.Format(nameof(AlertToastBody), () => _english.AlertToastBody(baseCode, rate, quoteCode), baseCode, rate, quoteCode);

    public string AlertToastSummary(int count) =>
        Text.Plural(nameof(AlertToastSummary), count, () => _english.AlertToastSummary(count));
}
