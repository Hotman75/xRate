using System.Globalization;
using xRate.Core.Alerts;
using xRate.Core.Charting;
using xRate.Core.History;
using xRate.Core.Settings;
using xRate.Core.Text;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Text;

/// <summary>English interface texts (reference for the resw files, used by tests and as fallback).</summary>
public sealed class EnglishAppTexts : IAppTexts
{
    public static EnglishAppTexts Instance { get; } = new();

    public ISyncTexts Sync => EnglishSyncTexts.Instance;

    public string Copied => "Copied";

    public string AmountIn(string code) => $"Amount in {code}";

    public string ComputedAmount(string amount, string code) => $"Result: {amount} {code}";

    public string AmountEquals(string fromAmount, string fromCode, string toAmount, string toCode) =>
        $"{fromAmount} {fromCode} equals {toAmount} {toCode}";

    public string InvalidAmount => "Invalid amount";

    public string DivisionByZero => "Can't divide by zero";

    public string InvalidExpression => "Invalid expression";

    public string AmountTooHigh => "Amount too high";

    public string EditAmount => "Edit amount";

    public string CopyAmount => "Copy amount";

    public string CopyAmountWithCode => "Copy amount and code";

    public string CopyRate => "Copy rate";

    public string FavoritesHeader => "Favorites";

    public string FavoritesCount(int count) => count.ToString(CultureInfo.InvariantCulture);

    public string FavoritesCountAccessible(int count) =>
        count == 1 ? "1 currency" : $"{count.ToString(CultureInfo.InvariantCulture)} currencies";

    public string NoFavoritesTitle => "No favorites yet";

    public string NoFavoritesHelp => "Add a currency to convert into several at once.";

    public string FavoritesLimitReached(int max) =>
        $"You can have up to {max.ToString(CultureInfo.InvariantCulture)} favorites";

    public string TemporaryLimitReached(int max) =>
        $"You can show up to {max.ToString(CultureInfo.InvariantCulture)} temporary currencies. Remove one or add it to favorites.";

    public string AddToFavoritesNamed(string code) => $"Add {code} to favorites";

    public string RemoveTemporaryNamed(string code) => $"Remove {code} from the list";

    public string NotInFavorites => "not in favorites";

    public string FavoriteAdded(string code) => $"{code} added to favorites";

    public string QuickTableName(string fromCode, string toCode) => $"Quick table, {fromCode} to {toCode}";

    public string FromCode(string code) => $"from {code}";

    public string FavoriteRowAccessibleName(string code, string name, string amount, string? change) =>
        string.IsNullOrEmpty(change) ? $"{code}, {name}, {amount}" : $"{code}, {name}, {amount}, {change}";

    public string ChangeAccessible(TrendDirection direction, string percent) => direction switch
    {
        TrendDirection.Up => $"up {percent}",
        TrendDirection.Down => $"down {percent}",
        _ => "unchanged"
    };

    public string TrendChangeOver(string change, TrendPeriod period) => period switch
    {
        TrendPeriod.Month => $"{change} over 1 month",
        TrendPeriod.ThreeMonths => $"{change} over 3 months",
        TrendPeriod.Year => $"{change} over 1 year",
        _ => $"{change} over 1 week"
    };

    public string CopyAmountIn(string code) => $"Copy amount in {code}";

    public string ClickToEditAmount => "Click to edit amount";

    public string HistoryChartName(string fromCode, string toCode) => $"{fromCode} to {toCode} history chart";

    public string RangeShortLabel(HistoryRange range) => range switch
    {
        HistoryRange.Week => "1W",
        HistoryRange.Month => "1M",
        HistoryRange.ThreeMonths => "3M",
        HistoryRange.Year => "1Y",
        HistoryRange.FiveYears => "5Y",
        HistoryRange.Max => "Max",
        _ => throw new ArgumentOutOfRangeException(nameof(range))
    };

    public string RangeAccessibleName(HistoryRange range) => range switch
    {
        HistoryRange.Week => "1 week",
        HistoryRange.Month => "1 month",
        HistoryRange.ThreeMonths => "3 months",
        HistoryRange.Year => "1 year",
        HistoryRange.FiveYears => "5 years",
        HistoryRange.Max => "Maximum",
        _ => throw new ArgumentOutOfRangeException(nameof(range))
    };

    public string SetDefaultPair => "Set as default pair";

    public string ResetDefaultPair => "Reset to default pair";

    public string DefaultPairSaved(string fromCode, string toCode) => $"{fromCode} to {toCode} saved as default pair";

    public string DefaultPairRestored(string fromCode, string toCode) => $"Back to default pair, {fromCode} to {toCode}";

    public string DefaultPairFavoritesFull => "Can't restore the default pair: favorites are full";

    public string MoveUp => "Move up";

    public string MoveDown => "Move down";

    public string Remove => "Remove";

    public string ShowChart => "Show chart";

    public string HideChart => "Hide chart";

    public string HistoryUnavailable => "History unavailable";

    public string CompactMode => "Compact mode";

    public string CompactPinOnTop => "Pin on top";

    public string CompactUnpin => "Unpin";

    public string CompactExpand => "Expand";

    public string CompactClose => "Close";

    public string TrayOpen => "Open xRate";

    public string TrayQuit => "Quit xRate";

    public string TrayToolTip => "xRate";

    public string HotkeyStatusRegistered => "Shortcut active";

    public string HotkeyStatusConflict => "Shortcut in use by another app";

    public string HotkeyStatusSiblingConflict => "Same shortcut as another xRate shortcut";

    public string HotkeyStatusFailed => "Couldn't register shortcut";

    public string HotkeyStatusOff => "Off";

    public string ModifierKeyName(HotkeyModifiers modifier) => modifier switch
    {
        HotkeyModifiers.Control => "Ctrl",
        HotkeyModifiers.Alt => "Alt",
        HotkeyModifiers.Shift => "Shift",
        HotkeyModifiers.Win => "Win",
        _ => string.Empty
    };

    public string WelcomeTitle => "Welcome to xRate";

    public string WelcomeMessage => "Pick your currency and a few favorites to convert into several at once.";

    public string WelcomeStayInTray => "Keep xRate in the notification area";

    public string WelcomeGetStarted => "Get started";

    public string WelcomeSkip => "Skip";

    public string RatingTitle => "Enjoying xRate?";

    public string RatingMessage => "A rating in the Microsoft Store helps others find it.";

    public string RatingRateNow => "Rate now";

    public string RatingLater => "Later";

    public string AlertEditorTitle(string baseCode, string quoteCode) => $"Alert for {baseCode} to {quoteCode}";

    public string AlertSummaryAbove(string pair, string threshold) => $"{pair} above {threshold}";

    public string AlertSummaryBelow(string pair, string threshold) => $"{pair} below {threshold}";

    public string AlertCurrentRate(string baseCode, string rate, string quoteCode) =>
        $"Current rate: 1 {baseCode} = {rate} {quoteCode}";

    public string AlertHintAlreadyAbove =>
        "The rate is already above this threshold. You'll be notified the next time it crosses it.";

    public string AlertHintAlreadyBelow =>
        "The rate is already below this threshold. You'll be notified the next time it crosses it.";

    public string AlertStatusActive => "Active";

    public string AlertStatusOff => "Off";

    public string AlertStatusReached(string reachedOn) => $"Reached on {reachedOn}";

    public string AlertErrorThreshold => "Enter a rate greater than 0";

    public string AlertErrorTooMany =>
        $"You can have up to {AlertValidator.MaxAlerts.ToString(CultureInfo.InvariantCulture)} alerts";

    public string AlertErrorSameCurrency => "Choose two different currencies";

    public string AlertErrorSaveFailed => "Couldn't save the alert";

    public string AlertSaved => "Alert saved";

    public string AlertDeleted => "Alert deleted";

    public string AlertsBackgroundOff => "Background checks are off. Alerts are checked only while xRate is open.";

    public string AlertsNotificationsOff => "Notifications are off for xRate. Turn them on in Windows Settings.";

    public string AlertItemName(string summary, string status) => $"{summary}, {status}";

    public string AlertEditName(string summary) => $"Edit alert {summary}";

    public string AlertDeleteName(string summary) => $"Delete alert {summary}";

    public string AlertToggleName(string summary) => $"Turn on alert {summary}";

    public string AlertToastTitleAbove(string pair, string threshold) => $"{pair} is above {threshold}";

    public string AlertToastTitleBelow(string pair, string threshold) => $"{pair} is below {threshold}";

    public string AlertToastBody(string baseCode, string rate, string quoteCode) => $"1 {baseCode} = {rate} {quoteCode}";

    public string AlertToastSummary(int count) =>
        count == 1 ? "1 rate alert reached" : $"{count.ToString(CultureInfo.InvariantCulture)} rate alerts reached";

    public string WidgetEquals => "equals";

    public string WidgetEmpty => "Add favorites in xRate";

    public string WidgetRefresh => "Refresh";

    public string WidgetSwap => "Swap";

    public string WidgetNext => "Next favorite";

    public string JumpListCompactWindow => "Compact window";

    public string JumpListQuickConvert => "Quick convert";

    public string JumpListConvertClipboard => "Convert clipboard";

    // ---------- Fees, dated rates, history, backup ----------

    public string FeesAndCustomRates => "Fees and custom rates…";

    public string FeesHeader => "Fees";

    public string Fee => "Fee";

    public string FeePresetLabel => "Preset";

    public string FeePresetName(FeePreset preset) => preset switch
    {
        FeePreset.Visa => "Visa",
        FeePreset.Mastercard => "Mastercard",
        FeePreset.Bank => "Bank",
        FeePreset.Custom => "Custom",
        _ => "None",
    };

    public string FeeHint => "Typical values. Check your bank's terms.";

    public string BankCheckHeader => "Check your bank's fee";

    public string BankCheckPaid => "You paid";

    public string BankCheckReceived => "You received";

    public string BankCheckHint => "Enter what you paid and what you received to compare with the market rate.";

    public string BankCheckNoRate => "No market rate for this pair yet.";

    public string BankCheckApply => "Use as my fee";

    public string BankCheckRate(string rate, string gap) => $"Bank rate {rate} · {gap}";

    public string BankCheckBelowMarket(string percent) => $"{percent}% below market";

    public string BankCheckAboveMarket(string percent) => $"{percent}% above market";

    public string BankCheckAtMarket => "same as market";

    public string BankCheckMarket(string rate) => $"Market {rate}";

    public string BankCheckCost(string amount) => $"costs you {amount}";

    public string BankCheckSaving(string amount) => $"saves you {amount}";

    public string FeePill(string percent) => $"Fee {percent}%";

    public string IncludingFee(string percent) => $"incl. {percent}% fee";

    public string SetCustomRate => "Set custom rate…";

    public string UseMarketRate => "Use market rate";

    public string CustomRateTag => "custom rate";

    public string ConvertAtPastDate => "Convert at a past date…";

    public string RatesOf(string date) => $"Rates of {date}";

    public string RateOf(string date) => $"rate of {date}";

    public string DateInFuture => "Date is in the future";

    public string NoRatesBefore => "No rates before Jan 4, 1999";

    public string NoRateForOn(string code, string date) => $"No rate for {code} on {date}";

    public string InvalidDate => "Invalid date";

    public string ClipboardShortcut => "Convert clipboard shortcut";

    public string ClipboardCopyResult => "Copy the result to the clipboard";

    public string ClipboardUseSelection => "Convert the selected text";

    public string QuickConvertShortcut => "Quick convert shortcut";

    public string QuickConvertShortcutDescription => "Open the quick converter from any app.";

    public string NothingToConvert => "Nothing to convert";

    public string ClipboardNoAmount => "The clipboard doesn't contain an amount.";

    public string RateOnDate(string rate, string date) => $"Rate {rate} · {date}";

    public string HistoryRate(string rate) => $"rate {rate}";

    public string QuickConvert => "Quick convert";

    public string TrayOfflineRatesFrom(string date) => $"Offline · rates from {date}";

    public string HistoryHeader => "History";

    public string NoConversionsYet => "No conversions yet";

    public string CopyResult => "Copy result";

    public string CopyReceipt => "Copy receipt";

    public string ClearHistory => "Clear history";

    public string KeepConversionHistory => "Keep conversion history";

    public string ChartCustomRange => "Custom";

    public string ChartFrom => "From";

    public string ChartTo => "To";

    public string ChartApply => "Apply";

    public string ChartLow => "Low";

    public string ChartHigh => "High";

    public string ChartAverage => "Avg";

    public string ExportCsv => "Export CSV";

    public string ChartWindowChange(string percent, int days) => $"{percent} {days}d";

    public string ChartWindowChangeAccessible(string change, int days) => $"{change} over the last {days} days";

    public string Saved => "Saved";

    public string ChartResetZoom => "Reset zoom";

    public string ChartZoomShowing(string fromDate, string toDate) => $"Showing {fromDate} to {toDate}";

    public string ChartZoomReset => "Zoom reset";

    public string ChartCompare => "Compare";



    public string CompareSeriesFrom(string startDate) => $"from {startDate}";

    public string CompareSeriesUnavailable => "unavailable";


    public string CompareLimitHint(int max) =>
        $"Up to {max.ToString(CultureInfo.InvariantCulture)} curves at a time. Turn one off to show another.";

    public string CompareLastCurveHint => "At least one curve stays on.";

    public string BackupHeader => "Backup";

    public string ExportSettings => "Export settings…";

    public string ImportSettings => "Import settings…";

    public string SettingsImported => "Settings imported";

    public string BackupImportFailed => "This file can't be imported.";

    public string BackupImportPartial => "Settings imported, but some alerts couldn't be added.";

    public string BackupExportFailed => "The settings couldn't be exported.";

    public string LanguageSystemDefault => "System default";

    public string LanguageRestartRequired => "Restart xRate to apply the language.";

    public string StartWithWindows => "Start with Windows";

    public string StartupDisabledByUser => "Turned off in Windows settings";

    public string StartupManagedByPolicy => "Managed by your organization";

    public string OpenWindowsSettings => "Open Windows settings";

    public string StartupStayInTrayHint => "Turn on \"Keep xRate in the notification area\" to start in the background.";
}
