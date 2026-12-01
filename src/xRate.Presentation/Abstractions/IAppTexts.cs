using xRate.Core.Charting;
using xRate.Core.History;
using xRate.Core.Settings;
using xRate.Core.Text;

namespace xRate.Presentation.Abstractions;

/// <summary>
/// Textes d'interface localisés (fichiers resw côté app). Contrat à compléter au fil des ViewModels.
/// Référence anglaise : <see cref="Text.EnglishAppTexts"/>.
/// </summary>
public interface IAppTexts
{
    /// <summary>Textes de la ligne de synchro et des badges (partagés avec le Core).</summary>
    ISyncTexts Sync { get; }

    /// <summary>"Copied" (confirmation after a copy).</summary>
    string Copied { get; }

    /// <summary>"Amount in {code}" (accessible name of an amount field).</summary>
    string AmountIn(string code);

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

    // ---------- Écran v2 (phase 3) ----------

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

    /// <summary>"from {code}" (source card, when its amount is driven by an edited row).</summary>
    string FromCode(string code);

    /// <summary>"{code}, {name}, {amount}, {change}" (accessible name of a favorite row; change omitted when empty).</summary>
    string FavoriteRowAccessibleName(string code, string name, string amount, string? change);

    /// <summary>"up {percent}" / "down {percent}" / "unchanged" (spoken change; percent without sign, e.g. "0.4 %").</summary>
    string ChangeAccessible(TrendDirection direction, string percent);

    /// <summary>"Copy amount in {code}" (accessible name of a row copy button).</summary>
    string CopyAmountIn(string code);

    /// <summary>"Click to edit amount" (tooltip of the selected row amount).</summary>
    string ClickToEditAmount { get; }

    /// <summary>"{from} to {to} history chart" (accessible name of the chart).</summary>
    string HistoryChartName(string fromCode, string toCode);

    /// <summary>"1W" / "1M" / "1Y" / "5Y" (range segment label).</summary>
    string RangeShortLabel(HistoryRange range);

    /// <summary>"1 week" / "1 month" / "1 year" / "5 years" (accessible name of a range segment).</summary>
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

    // ---------- Compact, raccourci, zone de notification (phase 4) ----------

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

    /// <summary>"Couldn't register shortcut" (hotkey status: failure).</summary>
    string HotkeyStatusFailed { get; }

    /// <summary>"Off" (hotkey status: disabled).</summary>
    string HotkeyStatusOff { get; }

    /// <summary>"Ctrl" / "Alt" / "Shift" / "Win" (name of a single modifier key; empty for None or a combination).</summary>
    string ModifierKeyName(HotkeyModifiers modifier);

    // ---------- Accueil et demande de note (phase 5) ----------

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

    // ---------- Alertes de taux et widget (phase 6) ----------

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
}
