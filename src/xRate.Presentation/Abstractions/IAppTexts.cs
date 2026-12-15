using xRate.Core.Charting;
using xRate.Core.History;
using xRate.Core.Settings;
using xRate.Core.Text;

namespace xRate.Presentation.Abstractions;

/// <summary>
/// Localized UI texts (resw files on the app side). Contract extended as view models need new texts.
/// English reference: <see cref="Text.EnglishAppTexts"/>.
/// </summary>
public interface IAppTexts
{
    /// <summary>Texts of the sync line and of the badges (shared with the Core).</summary>
    ISyncTexts Sync { get; }

    /// <summary>"Copied" (confirmation after a copy).</summary>
    string Copied { get; }

    /// <summary>"Amount in {code}" (accessible name of an amount field).</summary>
    string AmountIn(string code);

    /// <summary>"Result: {amount} {code}" (accessible name of the computed amount shown next to the input).</summary>
    string ComputedAmount(string amount, string code);

    /// <summary>"{fromAmount} {fromCode} equals {toAmount} {toCode}" (announced when a row edit is validated).</summary>
    string AmountEquals(string fromAmount, string fromCode, string toAmount, string toCode);

    /// <summary>"Invalid amount" (row edit rejected).</summary>
    string InvalidAmount { get; }

    /// <summary>"Can't divide by zero" (source input error, e.g. "10/0").</summary>
    string DivisionByZero { get; }

    /// <summary>"Invalid expression" (source input error, unreadable expression).</summary>
    string InvalidExpression { get; }

    /// <summary>"Amount too high" (source input error, amount out of limits or not finite).</summary>
    string AmountTooHigh { get; }

    /// <summary>"Edit amount" (row context menu, shortcut F2).</summary>
    string EditAmount { get; }

    /// <summary>"Copy amount" (row context menu).</summary>
    string CopyAmount { get; }

    /// <summary>"Copy amount and code" (row context menu).</summary>
    string CopyAmountWithCode { get; }

    /// <summary>"Copy rate" (row context menu).</summary>
    string CopyRate { get; }

    // ---------- Main screen ----------

    /// <summary>"Favorites" (title of the favorites section).</summary>
    string FavoritesHeader { get; }

    /// <summary>"5" (counter next to the favorites title).</summary>
    string FavoritesCount(int count);

    /// <summary>"1 favorite" / "5 favorites" (accessible name of the counter).</summary>
    string FavoritesCountAccessible(int count);

    /// <summary>"No favorites yet" (empty state title).</summary>
    string NoFavoritesTitle { get; }

    /// <summary>Empty state help text, under <see cref="NoFavoritesTitle"/>.</summary>
    string NoFavoritesHelp { get; }

    /// <summary>"You can have up to {max} favorites" (Add currency refused, limit reached).</summary>
    string FavoritesLimitReached(int max);

    /// <summary>"You can show up to {max} temporary currencies. …" (temporary currency refused, limit reached).</summary>
    string TemporaryLimitReached(int max);

    /// <summary>"Add {code} to favorites" (star of a temporary row, picker star; accessible name).</summary>
    string AddToFavoritesNamed(string code);

    /// <summary>"Remove {code} from the list" (close button of a temporary row; accessible name).</summary>
    string RemoveTemporaryNamed(string code);

    /// <summary>"not in favorites" (suffix of the accessible name of a temporary row).</summary>
    string NotInFavorites { get; }

    /// <summary>"{code} added to favorites" (announced when a temporary currency becomes a favorite).</summary>
    string FavoriteAdded(string code);

    /// <summary>"Quick table, {from} to {to}" (accessible name of the 1 / 10 / 100 / 1000 table of a favorite row).</summary>
    string QuickTableName(string fromCode, string toCode);

    /// <summary>"from {code}" (source card, when its amount is driven by an edited row).</summary>
    string FromCode(string code);

    /// <summary>"{code}, {name}, {amount}, {change}" (accessible name of a favorite row; change omitted when empty).</summary>
    string FavoriteRowAccessibleName(string code, string name, string amount, string? change);

    /// <summary>"up {percent}" / "down {percent}" / "unchanged" (spoken change; percent without sign, e.g. "0.4 %").</summary>
    string ChangeAccessible(TrendDirection direction, string percent);

    /// <summary>
    /// "{change} over 1 week" / "1 month" / "3 months" / "1 year" (tooltip and accessible name of a favorite's change;
    /// change = <see cref="ChangeAccessible"/>, period = Settings "Trend period").
    /// </summary>
    string TrendChangeOver(string change, TrendPeriod period);

    /// <summary>"Copy amount in {code}" (accessible name of a row copy button).</summary>
    string CopyAmountIn(string code);

    /// <summary>"Click to edit amount" (tooltip of the selected row amount).</summary>
    string ClickToEditAmount { get; }

    /// <summary>"{from} to {to} history chart" (accessible name of the chart).</summary>
    string HistoryChartName(string fromCode, string toCode);

    /// <summary>"1W" / "1M" / "3M" / "1Y" / "5Y" / "Max" (range segment label).</summary>
    string RangeShortLabel(HistoryRange range);

    /// <summary>"1 week" / "1 month" / "3 months" / "1 year" / "5 years" / "Maximum" (accessible name of a range segment).</summary>
    string RangeAccessibleName(HistoryRange range);

    /// <summary>"Set as default pair" (source card menu).</summary>
    string SetDefaultPair { get; }

    /// <summary>"Reset to default pair" (source card menu).</summary>
    string ResetDefaultPair { get; }

    /// <summary>"{from} to {to} saved as default pair" (announced after Set).</summary>
    string DefaultPairSaved(string fromCode, string toCode);

    /// <summary>"Back to default pair, {from} to {to}" (announced after Reset).</summary>
    string DefaultPairRestored(string fromCode, string toCode);

    /// <summary>"Can't restore the default pair: favorites are full" (Reset refused, default currency can't be added).</summary>
    string DefaultPairFavoritesFull { get; }

    /// <summary>"Move up" (row context menu).</summary>
    string MoveUp { get; }

    /// <summary>"Move down" (row context menu).</summary>
    string MoveDown { get; }

    /// <summary>"Remove" (row context menu, shortcut Delete).</summary>
    string Remove { get; }

    /// <summary>"Show chart" (chart card collapse toggle, while the chart is collapsed).</summary>
    string ShowChart { get; }

    /// <summary>"Hide chart" (chart card collapse toggle, while the chart is expanded).</summary>
    string HideChart { get; }

    /// <summary>"History unavailable" (chart card empty state: no series for the pair).</summary>
    string HistoryUnavailable { get; }

    // ---------- Compact window, hotkey, notification area ----------

    /// <summary>"Compact mode" (main title bar button, tray menu item).</summary>
    string CompactMode { get; }

    /// <summary>"Pin on top" (compact window pin button, while not pinned).</summary>
    string CompactPinOnTop { get; }

    /// <summary>"Unpin" (compact window pin button, while pinned).</summary>
    string CompactUnpin { get; }

    /// <summary>"Expand" (compact window button, back to the main window).</summary>
    string CompactExpand { get; }

    /// <summary>"Close" (compact window close button).</summary>
    string CompactClose { get; }

    /// <summary>"Open xRate" (tray menu).</summary>
    string TrayOpen { get; }

    /// <summary>"Quit xRate" (tray menu).</summary>
    string TrayQuit { get; }

    /// <summary>"xRate" (tray icon tooltip).</summary>
    string TrayToolTip { get; }

    /// <summary>"Shortcut active" (hotkey status: registered).</summary>
    string HotkeyStatusRegistered { get; }

    /// <summary>"Shortcut in use by another app" (hotkey status: conflict).</summary>
    string HotkeyStatusConflict { get; }

    /// <summary>"Same shortcut as another xRate shortcut" (hotkey status: two xRate shortcuts share a combination).</summary>
    string HotkeyStatusSiblingConflict { get; }

    /// <summary>"Couldn't register shortcut" (hotkey status: failure).</summary>
    string HotkeyStatusFailed { get; }

    /// <summary>"Off" (hotkey status: disabled).</summary>
    string HotkeyStatusOff { get; }

    /// <summary>"Ctrl" / "Alt" / "Shift" / "Win" (name of a single modifier key; empty for None or a combination).</summary>
    string ModifierKeyName(HotkeyModifiers modifier);

    // ---------- Welcome and rating prompt ----------

    /// <summary>"Welcome to xRate" (welcome dialog title).</summary>
    string WelcomeTitle { get; }

    /// <summary>Welcome dialog text, under <see cref="WelcomeTitle"/>.</summary>
    string WelcomeMessage { get; }

    /// <summary>"Keep xRate in the notification area" (welcome dialog option, StayInTray).</summary>
    string WelcomeStayInTray { get; }

    /// <summary>"Get started" (welcome dialog primary button, Complete).</summary>
    string WelcomeGetStarted { get; }

    /// <summary>"Skip" (welcome dialog secondary button).</summary>
    string WelcomeSkip { get; }

    /// <summary>"Enjoying xRate?" (rating prompt title).</summary>
    string RatingTitle { get; }

    /// <summary>Rating prompt text, under <see cref="RatingTitle"/>.</summary>
    string RatingMessage { get; }

    /// <summary>"Rate now" (rating prompt button).</summary>
    string RatingRateNow { get; }

    /// <summary>"Later" (rating prompt button).</summary>
    string RatingLater { get; }

    // ---------- Rate alerts and widget ----------

    /// <summary>"Alert for EUR to USD" (alert editor title).</summary>
    string AlertEditorTitle(string baseCode, string quoteCode);

    /// <summary>"EUR/USD above 1.1000" (alert summary; <paramref name="threshold"/> already formatted).</summary>
    string AlertSummaryAbove(string pair, string threshold);

    /// <summary>"EUR/USD below 1.1000" (alert summary; <paramref name="threshold"/> already formatted).</summary>
    string AlertSummaryBelow(string pair, string threshold);

    /// <summary>"Current rate: 1 EUR = 1.1012 USD" (alert editor, under the threshold).</summary>
    string AlertCurrentRate(string baseCode, string rate, string quoteCode);

    /// <summary>Alert editor hint: the rate is already above an "Above" threshold (triggers at the next crossing).</summary>
    string AlertHintAlreadyAbove { get; }

    /// <summary>Alert editor hint: the rate is already below a "Below" threshold (triggers at the next crossing).</summary>
    string AlertHintAlreadyBelow { get; }

    /// <summary>"Active" (alert status: enabled, waiting for a crossing).</summary>
    string AlertStatusActive { get; }

    /// <summary>"Off" (alert status: disabled by the user).</summary>
    string AlertStatusOff { get; }

    /// <summary>"Reached on {reachedOn}" (alert status: one-shot alert triggered; <paramref name="reachedOn"/> already formatted).</summary>
    string AlertStatusReached(string reachedOn);

    /// <summary>"Enter a rate greater than 0" (alert editor error: invalid threshold).</summary>
    string AlertErrorThreshold { get; }

    /// <summary>"You can have up to 50 alerts" (alert editor error: list full).</summary>
    string AlertErrorTooMany { get; }

    /// <summary>"Choose two different currencies" (alert editor error: base = quote).</summary>
    string AlertErrorSameCurrency { get; }

    /// <summary>"Couldn't save the alert" (alert editor error: write failed or lock timeout).</summary>
    string AlertErrorSaveFailed { get; }

    /// <summary>"Alert saved" (announced after Save).</summary>
    string AlertSaved { get; }

    /// <summary>"Alert deleted" (announced after Delete).</summary>
    string AlertDeleted { get; }

    /// <summary>Alerts section status: background checks refused (alerts checked only while xRate is open).</summary>
    string AlertsBackgroundOff { get; }

    /// <summary>Alerts section status: notifications turned off for xRate in Windows.</summary>
    string AlertsNotificationsOff { get; }

    /// <summary>"{summary}, {status}" (accessible name of an alert in the list).</summary>
    string AlertItemName(string summary, string status);

    /// <summary>"Edit alert {summary}" (accessible name of the Edit button of an alert).</summary>
    string AlertEditName(string summary);

    /// <summary>"Delete alert {summary}" (accessible name of the Delete button of an alert).</summary>
    string AlertDeleteName(string summary);

    /// <summary>"Turn on alert {summary}" (accessible name of the switch of an alert).</summary>
    string AlertToggleName(string summary);

    /// <summary>"EUR/USD is above 1.1000" (notification title; <paramref name="threshold"/> already formatted).</summary>
    string AlertToastTitleAbove(string pair, string threshold);

    /// <summary>"EUR/USD is below 1.1000" (notification title; <paramref name="threshold"/> already formatted).</summary>
    string AlertToastTitleBelow(string pair, string threshold);

    /// <summary>"1 EUR = 1.1012 USD" (notification body; <paramref name="rate"/> already formatted).</summary>
    string AlertToastBody(string baseCode, string rate, string quoteCode);

    /// <summary>"1 rate alert reached" / "4 rate alerts reached" (summary notification beyond the per-check limit).</summary>
    string AlertToastSummary(int count);

    /// <summary>"equals" (widget, after "1 EUR").</summary>
    string WidgetEquals { get; }

    /// <summary>"Add favorites in xRate" (widget without favorites).</summary>
    string WidgetEmpty { get; }

    /// <summary>"Refresh" (widget refresh button).</summary>
    string WidgetRefresh { get; }

    /// <summary>"Swap" (tooltip of the small widget button that shows the pair the other way).</summary>
    string WidgetSwap { get; }

    /// <summary>"Next favorite" (tooltip of the small widget button that shows the next favorite).</summary>
    string WidgetNext { get; }

    // ---------- Jump List (right click on the taskbar icon) ----------

    /// <summary>"Compact window" (Jump List task).</summary>
    string JumpListCompactWindow { get; }

    /// <summary>"Quick convert" (Jump List task).</summary>
    string JumpListQuickConvert { get; }

    /// <summary>"Convert clipboard" (Jump List task).</summary>
    string JumpListConvertClipboard { get; }

    // ---------- Fees, dated rates, history, backup (dates and percents already formatted by the caller) ----------

    /// <summary>"Fees and custom rates…" (settings entry).</summary>
    string FeesAndCustomRates { get; }

    /// <summary>"Fees" (settings section header).</summary>
    string FeesHeader { get; }

    /// <summary>"Fee" (fee switch / amount label).</summary>
    string Fee { get; }

    /// <summary>"Preset" (fee preset picker label).</summary>
    string FeePresetLabel { get; }

    /// <summary>"None" / "Visa" / "Mastercard" / "Bank" / "Custom" (fee preset names).</summary>
    string FeePresetName(FeePreset preset);

    /// <summary>"Typical values. Check your bank's terms." (hint under the presets).</summary>
    string FeeHint { get; }

    /// <summary>"Check your bank's fee" (heading of the bank markup check, fees section).</summary>
    string BankCheckHeader { get; }

    /// <summary>"You paid" (bank check: amount and currency paid).</summary>
    string BankCheckPaid { get; }

    /// <summary>"You received" (bank check: amount and currency received).</summary>
    string BankCheckReceived { get; }

    /// <summary>Hint of the bank check before both amounts are entered.</summary>
    string BankCheckHint { get; }

    /// <summary>"No market rate for this pair yet." (bank check without a cached rate).</summary>
    string BankCheckNoRate { get; }

    /// <summary>"Use as my fee" (bank check: applies the markup as a custom fee).</summary>
    string BankCheckApply { get; }

    /// <summary>"Bank rate {0} · {1}"; {0} = "1 EUR = 1.0714 USD", {1} = gap ("1.1% below market").</summary>
    string BankCheckRate(string rate, string gap);

    /// <summary>"{0}% below market" ({0} = percent number without sign).</summary>
    string BankCheckBelowMarket(string percent);

    /// <summary>"{0}% above market" ({0} = percent number without sign).</summary>
    string BankCheckAboveMarket(string percent);

    /// <summary>"same as market" (markup under 0.05%).</summary>
    string BankCheckAtMarket { get; }

    /// <summary>"Market {0}" ({0} = market rate, "1.0834").</summary>
    string BankCheckMarket(string rate);

    /// <summary>"costs you {0}" ({0} = amount in the paid currency, "1.24 EUR").</summary>
    string BankCheckCost(string amount);

    /// <summary>"saves you {0}" ({0} = amount in the paid currency, "0.40 EUR").</summary>
    string BankCheckSaving(string amount);

    /// <summary>"Fee {0}%" (rate context bar pill).</summary>
    string FeePill(string percent);

    /// <summary>"incl. {0}% fee" (row and result suffix).</summary>
    string IncludingFee(string percent);

    /// <summary>"Set custom rate…" (favorite row menu).</summary>
    string SetCustomRate { get; }

    /// <summary>"Use market rate" (custom rate flyout, back to the market rate).</summary>
    string UseMarketRate { get; }

    /// <summary>"custom rate" (tag of a row using a custom rate).</summary>
    string CustomRateTag { get; }

    /// <summary>"Convert at a past date…" (source card menu).</summary>
    string ConvertAtPastDate { get; }

    /// <summary>"Rates of {0}" (rate context bar, date asked for).</summary>
    string RatesOf(string date);

    /// <summary>"rate of {0}" (effective date when different from the date asked for).</summary>
    string RateOf(string date);

    /// <summary>"Date is in the future".</summary>
    string DateInFuture { get; }

    /// <summary>"No rates before Jan 4, 1999".</summary>
    string NoRatesBefore { get; }

    /// <summary>"No rate for {0} on {1}" (code, date).</summary>
    string NoRateForOn(string code, string date);

    /// <summary>"Invalid date".</summary>
    string InvalidDate { get; }

    /// <summary>"Convert clipboard shortcut" (settings section).</summary>
    string ClipboardShortcut { get; }

    /// <summary>"Copy the result to the clipboard" (clipboard shortcut option).</summary>
    string ClipboardCopyResult { get; }

    /// <summary>"Convert the selected text" (clipboard shortcut option).</summary>
    string ClipboardUseSelection { get; }

    /// <summary>"Quick convert shortcut" (settings section).</summary>
    string QuickConvertShortcut { get; }

    /// <summary>"Open the quick converter from any app." (one-line description in the quick convert shortcut section).</summary>
    string QuickConvertShortcutDescription { get; }

    /// <summary>"Nothing to convert" (notification title).</summary>
    string NothingToConvert { get; }

    /// <summary>"The clipboard doesn't contain an amount." (notification body).</summary>
    string ClipboardNoAmount { get; }

    /// <summary>"Rate {0} · {1}" (notification body: rate, date).</summary>
    string RateOnDate(string rate, string date);

    /// <summary>"rate {0}" (second line of a history entry: rate already formatted).</summary>
    string HistoryRate(string rate);

    /// <summary>"Quick convert" (tray menu, id 4).</summary>
    string QuickConvert { get; }

    /// <summary>"Offline · rates from {0}" (tray tooltip).</summary>
    string TrayOfflineRatesFrom(string date);

    /// <summary>"History" (conversion history panel header and footer button). "Remove" reuses <see cref="Remove"/>.</summary>
    string HistoryHeader { get; }

    /// <summary>"No conversions yet" (empty history).</summary>
    string NoConversionsYet { get; }

    /// <summary>"Copy result" (history item menu).</summary>
    string CopyResult { get; }

    /// <summary>"Copy receipt" (history item menu): dated receipt of the conversion.</summary>
    string CopyReceipt { get; }

    /// <summary>"Clear history".</summary>
    string ClearHistory { get; }

    /// <summary>"Keep conversion history" (settings switch).</summary>
    string KeepConversionHistory { get; }

    /// <summary>"Custom" (chart free range).</summary>
    string ChartCustomRange { get; }

    /// <summary>"From" (custom range flyout).</summary>
    string ChartFrom { get; }

    /// <summary>"To" (custom range flyout).</summary>
    string ChartTo { get; }

    /// <summary>"Apply" (custom range flyout).</summary>
    string ChartApply { get; }

    /// <summary>"Low" (chart statistics).</summary>
    string ChartLow { get; }

    /// <summary>"High" (chart statistics).</summary>
    string ChartHigh { get; }

    /// <summary>"Avg" (chart statistics).</summary>
    string ChartAverage { get; }

    /// <summary>"Export CSV" (chart menu).</summary>
    string ExportCsv { get; }

    /// <summary>"0.42 % 7d" (compact change pill of the chart legend; percent without sign, the arrow carries it).</summary>
    string ChartWindowChange(string percent, int days);

    /// <summary>"{change} over the last {days} days" (accessible name of a change pill; change = <see cref="ChangeAccessible"/>).</summary>
    string ChartWindowChangeAccessible(string change, int days);

    /// <summary>"Saved" (toast after an export).</summary>
    string Saved { get; }

    // ---------- Chart zoom and Compare mode ----------

    /// <summary>"Reset zoom" (chart reset zoom button: accessible name and tooltip).</summary>
    string ChartResetZoom { get; }

    /// <summary>"Showing {fromDate} to {toDate}" (announced after each zoom; dates already formatted).</summary>
    string ChartZoomShowing(string fromDate, string toDate);

    /// <summary>"Zoom reset" (announced after the zoom is reset).</summary>
    string ChartZoomReset { get; }

    /// <summary>"Compare" (tooltip and accessible name of the chart Compare toggle).</summary>
    string ChartCompare { get; }

    /// <summary>"from {startDate}" (legend chip of a series that starts late; date already formatted, e.g. "Mar 2021").</summary>
    string CompareSeriesFrom(string startDate);

    /// <summary>"unavailable" (legend chip of a series without data).</summary>
    string CompareSeriesUnavailable { get; }

    /// <summary>
    /// "Up to {max} curves at a time. Turn one off to show another." (Compare mode, more currencies shown than curves;
    /// hint under the chips and help text of the disabled chips).
    /// </summary>
    string CompareLimitHint(int max);

    /// <summary>"At least one curve stays on." (tooltip of the last active Compare chip).</summary>
    string CompareLastCurveHint { get; }

    /// <summary>"Backup" (settings section).</summary>
    string BackupHeader { get; }

    /// <summary>"Export settings…".</summary>
    string ExportSettings { get; }

    /// <summary>"Import settings…".</summary>
    string ImportSettings { get; }

    /// <summary>"Settings imported" (toast).</summary>
    string SettingsImported { get; }

    /// <summary>"This file can't be imported." (import error).</summary>
    string BackupImportFailed { get; }

    /// <summary>"Settings imported, but some alerts couldn't be added." (preferences written, alerts not all added).</summary>
    string BackupImportPartial { get; }

    /// <summary>"The settings couldn't be exported." (export error).</summary>
    string BackupExportFailed { get; }

    /// <summary>"System default" (language setting: follow the Windows display language).</summary>
    string LanguageSystemDefault { get; }

    /// <summary>"Restart xRate to apply the language." (language setting, shown when the choice differs from the
    /// language in use).</summary>
    string LanguageRestartRequired { get; }

    // ---------- Start with Windows (settings) ----------

    /// <summary>"Start with Windows" (settings switch).</summary>
    string StartWithWindows { get; }

    /// <summary>"Turned off in Windows settings" (start with Windows status: disabled by the user in Windows).</summary>
    string StartupDisabledByUser { get; }

    /// <summary>"Managed by your organization" (start with Windows status: set by a policy).</summary>
    string StartupManagedByPolicy { get; }

    /// <summary>"Open Windows settings" (link to ms-settings:startupapps).</summary>
    string OpenWindowsSettings { get; }

    /// <summary>Hint shown when start with Windows is on and "Keep in tray" is off (the window would open at sign-in).</summary>
    string StartupStayInTrayHint { get; }
}
