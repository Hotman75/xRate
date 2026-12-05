using xRate.Core.Text;

namespace xRate.Presentation.Palette;

/// <summary>
/// Texts of the Command Palette extension. One member per resw key of <c>xRateExt/Strings/en-US/Resources.resw</c>
/// (same name; methods take the <c>{0}</c> argument of the key). English: <see cref="EnglishPaletteTexts"/>;
/// localized: implemented in the extension over MRT (<c>Loc</c>).
/// </summary>
public interface IPaletteTexts
{
    /// <summary>Sync texts (keys <c>Sync*</c>).</summary>
    ISyncTexts Sync { get; }

    // Existing v1 texts.

    /// <summary>Home row title ("Enter Amount...").</summary>
    string EnterAmount { get; }

    string AmountTooHigh { get; }

    string AmountError { get; }

    string CopyResult { get; }

    string CopyRate { get; }

    string CopyIsoCode { get; }

    string SupportedCurrencies { get; }

    /// <summary>Catalog header title ("Code").</summary>
    string CurrenciesHeaderTitle { get; }

    /// <summary>Catalog header subtitle ("Name · Symbol").</summary>
    string CurrenciesHeaderSubtitle { get; }

    string Settings { get; }

    string SettingsDefaultFrom { get; }

    string SettingsDefaultTo { get; }

    /// <summary>Label of the "decimal separator in copies" list of the settings form.</summary>
    string SettingsCopySeparator { get; }

    string SettingsCopySeparatorAutomatic { get; }

    string SettingsCopySeparatorPeriod { get; }

    string SettingsCopySeparatorComma { get; }

    string SaveSettings { get; }

    string DesktopApp { get; }

    string RefreshRates { get; }

    // Additional texts.

    /// <summary>Search box hint of the main page.</summary>
    string Placeholder { get; }

    string Favorites { get; }

    /// <summary>Top-level command title of the favorites page ("xRate favorites").</summary>
    string FavoritesTopLevelTitle { get; }

    string FavoritesPlaceholder { get; }

    string FavoritesEmpty { get; }

    /// <summary>"Open xRate to manage favorites" (preferences.json absent).</summary>
    string FavoritesOpenAppHint { get; }

    /// <summary>Subtitle of the source row of the favorites page.</summary>
    string FavoriteSourceSubtitle { get; }

    string CopyWithCode { get; }

    string CopyRawValue { get; }

    string CopyName { get; }

    string OpenInXRate { get; }

    string AddToFavorites { get; }

    string RemoveFromFavorites { get; }

    /// <summary>Toast after adding <paramref name="code"/>.</summary>
    string FavoriteAdded(string code);

    /// <summary>Toast after removing <paramref name="code"/>.</summary>
    string FavoriteRemoved(string code);

    /// <summary>Toast when the list already holds <paramref name="max"/> favorites.</summary>
    string FavoritesFull(int max);

    /// <summary>Toast when preferences.json cannot be edited.</summary>
    string FavoritesUnavailable { get; }

    string UnknownCurrency(string word);

    string AmbiguousCurrency(string word);

    string DivisionByZero { get; }

    string MissingRate(string code);

    string MissingTarget { get; }

    /// <summary>Subtitle of the total row of a multi-term query.</summary>
    string TotalSubtitle { get; }

    string SectionFiat { get; }

    string SectionMetals { get; }

    string SectionCrypto { get; }

    string TagFavorite { get; }

    string TagSource { get; }

    /// <summary>Subtitle of the conversion shown outside the page (fallback item).</summary>
    string FallbackSubtitle { get; }

    /// <summary>
    /// Title of the pending row while rates load, v1 "{amount} {from} to {to}" ("100 USD to EUR").
    /// Has an English default so that existing implementations keep compiling;
    /// resw key to add: <c>PendingConversion</c> ("{0} {1} to {2}").
    /// </summary>
    string PendingConversion(string amount, string source, string target) => $"{amount} {source} to {target}";

    // ---------- Fees, custom and dated rates (English defaults so that existing implementations keep compiling) ----------

    /// <summary>"incl. {0}% fee" (tag of a result with a fee; <paramref name="percent"/> already formatted).</summary>
    string TagFee(string percent) => $"incl. {percent}% fee";

    /// <summary>"custom rate" (tag of a result using a custom rate).</summary>
    string TagCustomRate => "custom rate";

    /// <summary>"rate of {0}" (tag when the effective date differs from the date asked for).</summary>
    string TagRateOf(string date) => $"rate of {date}";

    /// <summary>"Rates of {0}" (subtitle of a dated conversion).</summary>
    string RatesOf(string date) => $"Rates of {date}";

    string DateInFuture => "Date is in the future";

    string NoRatesBefore => "No rates before Jan 4, 1999";

    /// <summary>"No rate for {0} on {1}" (code, date already formatted).</summary>
    string NoRateForOn(string code, string date) => $"No rate for {code} on {date}";

    string InvalidDate => "Invalid date";

    /// <summary>"Past dates aren't supported here" (favorites page: a dated query is refused, never shown at today's rates).</summary>
    string PastDatesNotSupported => "Past dates aren't supported here";

    // ---------- Top-level commands, settings form and toasts (English defaults so that other implementations keep compiling) ----------

    /// <summary>Subtitle of the top-level "xRate" command.</summary>
    string MainCommandSubtitle => "Convert currencies, metals and crypto";

    /// <summary>Subtitle of the top-level "xRate favorites" command.</summary>
    string FavoritesCommandSubtitle => "Convert an amount into all your favorites";

    /// <summary>Toast after the settings form was saved.</summary>
    string SettingsSaved => "Settings saved";

    /// <summary>Toast when the settings form could not be saved or its inputs were unreadable.</summary>
    string SettingsSaveFailed => "Couldn't save settings";

    /// <summary>Toast when the app is absent, just before its Store listing opens.</summary>
    string AppNotInstalled => "xRate isn't installed. Opening the Microsoft Store…";

    /// <summary>Toast when <paramref name="code"/> is the favorites source and cannot be added (<c>IsSource</c>).</summary>
    string FavoriteIsSource(string code) => $"{code} is the favorites source currency";

    /// <summary>Toast when <paramref name="code"/> is not a valid currency code (<c>InvalidCode</c>; settings form).</summary>
    string FavoriteInvalidCode(string code) => $"“{code}” isn't a valid currency code";

    /// <summary>Toast when "Refresh rates" failed.</summary>
    string RefreshFailed => "Couldn't refresh rates";

    /// <summary>
    /// "Did you mean {0}?" (subtitle of an ambiguous-currency error); <paramref name="candidates"/> already
    /// joined ("MXN, ARS, CLP").
    /// </summary>
    string DidYouMean(string candidates) => $"Did you mean {candidates}?";

    /// <summary>Toast when a palette command failed unexpectedly (<c>SafeInvoke</c>).</summary>
    string CommandFailed => "Something went wrong. Please try again.";

    // ---------- Extension pages and actions (English defaults so that other implementations keep compiling) ----------

    /// <summary>"{0}% 7d": tag of a favorite with its 7-day change; <paramref name="change"/> already signed and formatted.</summary>
    string TagWeekChange(string change) => $"{change}% 7d";

    /// <summary>"{0}%": change of a history row; <paramref name="change"/> already signed and formatted.</summary>
    string ChangePercent(string change) => $"{change}%";

    /// <summary>"History": action and page title.</summary>
    string History => "History";

    string RangeWeek => "1 week";

    string RangeMonth => "1 month";

    string RangeThreeMonths => "3 months";

    string RangeYear => "1 year";

    string RangeFiveYears => "5 years";

    string RangeMax => "Maximum";

    /// <summary>"Since {0}": label of a range unknown to this version (versions out of step); date already formatted.</summary>
    string RangeSince(string date) => $"Since {date}";

    /// <summary>"Low {0} · High {1} · Avg {2}": subtitle of a history row (rates already formatted).</summary>
    string HistoryStats(string low, string high, string average) => $"Low {low} · High {high} · Avg {average}";

    string CopyAsCsv => "Copy as CSV";

    string HistoryLoading => "Loading history…";

    string HistoryUnavailable => "History unavailable";

    /// <summary>"Loading rates…": rows of a dated favorites query while its rates load.</summary>
    string LoadingRates => "Loading rates…";

    /// <summary>"Swap currencies": action of a result.</summary>
    string SwapCurrencies => "Swap currencies";

    string MoveUp => "Move up";

    string MoveDown => "Move down";

    /// <summary>"Recent conversions": page title and home link.</summary>
    string RecentConversions => "Recent conversions";

    string NoConversionsYet => "No conversions yet";

    /// <summary>"Rate alerts": page title and home link.</summary>
    string RateAlerts => "Rate alerts";

    string NoAlerts => "No alerts yet";

    /// <summary>"{0} above {1}": alert title; <paramref name="pair"/> "EUR/USD", <paramref name="threshold"/> formatted.</summary>
    string AlertAbove(string pair, string threshold) => $"{pair} above {threshold}";

    /// <summary>"{0} below {1}": alert title; <paramref name="pair"/> "EUR/USD", <paramref name="threshold"/> formatted.</summary>
    string AlertBelow(string pair, string threshold) => $"{pair} below {threshold}";

    /// <summary>Status tag of an enabled alert.</summary>
    string AlertActive => "active";

    /// <summary>Status tag of a disabled alert.</summary>
    string AlertOff => "off";

    /// <summary>"reached on {0}": status tag of a one-shot alert turned off by its trigger (local date and time).</summary>
    string AlertReachedOn(string date) => $"reached on {date}";

    /// <summary>"Current rate: {0}": subtitle of an alert (rate already formatted).</summary>
    string AlertCurrentRate(string rate) => $"Current rate: {rate}";

    string CreateAlertInXRate => "Create an alert in xRate";

    /// <summary>"Convert clipboard": page title and home link.</summary>
    string ConvertClipboard => "Convert clipboard";

    string NothingToConvert => "Nothing to convert";

    string ClipboardNoAmount => "The clipboard doesn't contain an amount.";

    /// <summary>"Fees": page title and home link.</summary>
    string Fees => "Fees";

    /// <summary>"Preset": label of the fee preset choice.</summary>
    string FeePreset => "Preset";

    string FeePresetNone => "None";

    string FeePresetBank => "Bank";

    string FeePresetCustom => "Custom";

    /// <summary>"{0} ({1}%)": a fee preset with its percentage ("Visa (0.4%)"); <paramref name="percent"/> already formatted.</summary>
    string FeePresetOption(string name, string percent) => $"{name} ({percent}%)";

    /// <summary>"Custom fee (%)": label of the custom percentage input.</summary>
    string FeeCustomPercent => "Custom fee (%)";

    string SaveFee => "Save fee";

    string FeeSaved => "Fee saved";

    string FeeSaveFailed => "Couldn't save the fee";

    /// <summary>"Enter a fee between {0}% and {1}%" (bounds already formatted).</summary>
    string FeeInvalid(string min, string max) => $"Enter a fee between {min}% and {max}%";

    /// <summary>Toast when preferences.json cannot be edited (fee form).</summary>
    string FeeUnavailable => "Fees unavailable — open xRate first";

    /// <summary>
    /// "Cached {0} · updating…": tag of a result shown from a stale cache while it is refreshed;
    /// <paramref name="age"/> already formatted ("3 h ago").
    /// </summary>
    string StaleRatesRefreshing(string age) => $"Cached {age} · updating…";

    // ---------- Sections, examples, readings (wave 2) ----------

    /// <summary>"Favorites": home section of the default pair rate.</summary>
    string SectionFavorites => "Favorites";

    /// <summary>"Examples": home section of the example queries.</summary>
    string SectionExamples => "Examples";

    /// <summary>"Tools": home section of the links to the other pages.</summary>
    string SectionTools => "Tools";

    /// <summary>"Conversions": section of the result rows.</summary>
    string SectionConversions => "Conversions";

    /// <summary>"Other reading": section of the result of the other reading of an ambiguous number.</summary>
    string SectionOtherReading => "Other reading";

    /// <summary>Subtitle of the example "250 eur to usd, gbp, jpy".</summary>
    string ExampleSeveralTargets => "Convert to several currencies";

    /// <summary>Subtitle of the example "100 usd + 50 eur in gbp".</summary>
    string ExampleAddAmounts => "Add amounts in different currencies";

    /// <summary>Subtitle of the example "100 usd to eur on 2024-03-01".</summary>
    string ExamplePastDate => "Use the rate of a past date";

    /// <summary>"Other reading: {0}": subtitle of the other reading; <paramref name="reading"/> is the amount read the other way ("1.234 EUR").</summary>
    string OtherReading(string reading) => $"Other reading: {reading}";

    /// <summary>"{0} → {1}": tag of a corrected currency word ("uds → USD").</summary>
    string TagCorrection(string typed, string code) => $"{typed} → {code}";

    /// <summary>"Rate": Details pane key.</summary>
    string DetailsRate => "Rate";

    /// <summary>"Inverse rate": Details pane key.</summary>
    string DetailsInverse => "Inverse rate";

    /// <summary>"Source": Details pane key (rates provider, or date of a dated rate).</summary>
    string DetailsSource => "Source";

    /// <summary>"Updated": Details pane key of the freshness ("Rates from 27/11 · 12 min ago").</summary>
    string DetailsUpdated => "Updated";

    /// <summary>"Out of date": warning tag of stale rates in the Details pane.</summary>
    string DetailsOutOfDate => "Out of date";

    /// <summary>"Last {0} days": Details pane key of the 7 and 30-day statistics.</summary>
    string DetailsLastDays(int days) => $"Last {days} days";

    /// <summary>"Low {0}": lowest rate of a window; <paramref name="rate"/> already formatted.</summary>
    string DetailsLow(string rate) => $"Low {rate}";

    /// <summary>"High {0}": highest rate of a window; <paramref name="rate"/> already formatted.</summary>
    string DetailsHigh(string rate) => $"High {rate}";

    /// <summary>"Amounts": title of the 1 / 10 / 100 / 1000 table of the Details pane.</summary>
    string DetailsAmounts => "Amounts";

    /// <summary>"Before fees": Details pane key of the amount at the market rate.</summary>
    string DetailsBeforeFees => "Before fees";

    /// <summary>"After fees": Details pane key of the amount with the fee.</summary>
    string DetailsAfterFees => "After fees";

    /// <summary>"{0} ({1}% fee)": amount after fees with the fee percentage, both already formatted.</summary>
    string DetailsAfterFeesValue(string amount, string percent) => $"{amount} ({percent}% fee)";

    /// <summary>"Conversion to target {0}": settings name of the extra root result of the 2nd / 3rd target.</summary>
    string FallbackExtraTarget(int position) => $"Conversion to target {position}";

    /// <summary>"Copy sentence": copies "100.00 EUR = 108.34 USD".</summary>
    string CopySentence => "Copy sentence";

    /// <summary>"Copy receipt": copies the dated receipt of a conversion.</summary>
    string CopyReceipt => "Copy receipt";

    /// <summary>"Create alert": opens the alert form of xRate on the pair of a result.</summary>
    string CreateAlert => "Create alert";

    /// <summary>"Copied to clipboard": toast after a copy.</summary>
    string CopiedToClipboard => "Copied to clipboard";

    /// <summary>"All": catalog filter showing every currency.</summary>
    string FilterAll => "All";

    /// <summary>Second line of the empty favorites page.</summary>
    string FavoritesEmptyHint => "Add currencies from the catalog or from any result";

    /// <summary>Second line of the empty alerts page.</summary>
    string AlertsEmptyHint => "Get notified when a rate crosses a threshold";

    /// <summary>Second line of the empty recent conversions page.</summary>
    string ConversionsEmptyHint => "Your conversions in xRate and in the palette appear here";

    /// <summary>"Convert an amount": action of the empty recent conversions page (opens the main page).</summary>
    string StartConverting => "Convert an amount";

    /// <summary>Second line of the history page when the history is unavailable.</summary>
    string HistoryEmptyHint => "Check your connection, then refresh the rates";

    /// <summary>Home example query of several targets, in the words of the language (read by the parser).</summary>
    string ExampleQuerySeveralTargets => "250 eur to usd, gbp, jpy";

    /// <summary>Home example query adding amounts in different currencies.</summary>
    string ExampleQueryAddAmounts => "100 usd + 50 eur in gbp";

    /// <summary>Home example query at the rate of a past date.</summary>
    string ExampleQueryPastDate => "100 usd to eur on 2024-03-01";

    /// <summary>"Currency ticker": title of the Dock band of the favorite pairs.</summary>
    string DockBandTitle => "Currency ticker";

    // ---------- Bank markup ("112 eur = 120 usd"): rate applied by the bank against the market rate ----------

    /// <summary>"Bank rate {0} · {1}": title; {0} = "1 EUR = 1.0714 USD", {1} = gap ("1.1% below market").</summary>
    string BankMarkupTitle(string rate, string gap) => $"Bank rate {rate} · {gap}";

    /// <summary>"{0}% below market": the bank rate is worse than the market rate by {0} percent.</summary>
    string BankMarkupBelowMarket(string percent) => $"{percent}% below market";

    /// <summary>"{0}% above market": the bank rate is better than the market rate by {0} percent.</summary>
    string BankMarkupAboveMarket(string percent) => $"{percent}% above market";

    /// <summary>"same as market": the bank rate matches the market rate (to 0.1%).</summary>
    string BankMarkupAtMarket => "same as market";

    /// <summary>"Market {0}": subtitle part, {0} = market rate ("1.0834").</summary>
    string BankMarkupMarket(string rate) => $"Market {rate}";

    /// <summary>"costs you {0}": subtitle part, {0} = amount lost in the paid currency ("1.24 EUR").</summary>
    string BankMarkupCost(string amount) => $"costs you {amount}";

    /// <summary>"saves you {0}": subtitle part, {0} = amount gained in the paid currency ("0.40 EUR").</summary>
    string BankMarkupSaving(string amount) => $"saves you {amount}";

    // ---------- Command Palette SDK (toast button, status message) ----------

    /// <summary>"Undo": button of the toast shown after removing a favorite.</summary>
    string Undo => "Undo";

    /// <summary>"Restored {0}": toast after the removal of <paramref name="code"/> was undone.</summary>
    string FavoriteRestored(string code) => $"Restored {code}";

    /// <summary>"Refreshing rates…": status message while a manual "Refresh rates" runs.</summary>
    string RefreshingRates => "Refreshing rates…";

    // ---------- Home favorites and tools (list redesign) ----------

    /// <summary>"{0} to {1}": subtitle of a home favorite pair ("Euro to US dollar"); names or codes of the currencies.</summary>
    string PairNames(string source, string target) => $"{source} to {target}";

    /// <summary>"Copy raw rate": copies the unformatted rate of a result ("1.0834").</summary>
    string CopyRawRate => "Copy raw rate";

    /// <summary>Subtitle of the home "Favorites" link.</summary>
    string ToolFavoritesSubtitle => "Choose and reorder your currencies";

    /// <summary>Subtitle of the home "Convert clipboard" link.</summary>
    string ToolClipboardSubtitle => "Convert the amount you copied";

    /// <summary>Subtitle of the home "Recent conversions" link.</summary>
    string ToolRecentConversionsSubtitle => "Your last conversions";

    /// <summary>Subtitle of the home "Rate alerts" link.</summary>
    string ToolRateAlertsSubtitle => "Get notified when a rate moves";

    /// <summary>Subtitle of the home "Fees" link.</summary>
    string ToolFeesSubtitle => "Card and bank fees";

    // ---------- Details pane (redesign): Markdown body and hero caption ----------

    /// <summary>"{0} converted to {1}": line under the converted amount; {0} = "250.00 EUR", {1} = target currency name.</summary>
    string DetailsConvertedTo(string amount, string currency) => $"{amount} converted to {currency}";

    /// <summary>"Low": header of the low column of the trend table.</summary>
    string DetailsLowHeader => "Low";

    /// <summary>"High": header of the high column of the trend table.</summary>
    string DetailsHighHeader => "High";

    /// <summary>"Change": header of the change column of the trend table.</summary>
    string DetailsChangeHeader => "Change";

    /// <summary>"{0}d": short label of a window of the trend table ("7d", "30d").</summary>
    string DetailsWindowShort(int days) => $"{days}d";

    /// <summary>"{0} · {1} days": label of the hero card; {0} = "EUR → USD", {1} = days of the chart.</summary>
    string DetailsHeroPeriod(string pair, int days) => $"{pair} · {days} days";
}
