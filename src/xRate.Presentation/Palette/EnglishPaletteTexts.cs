using xRate.Core.Text;

namespace xRate.Presentation.Palette;

/// <summary>
/// English palette texts: v1 strings kept verbatim, new ones identical to <c>xRateExt/Strings/en-US/Resources.resw</c>.
/// </summary>
public sealed class EnglishPaletteTexts : IPaletteTexts
{
    public static EnglishPaletteTexts Instance { get; } = new();

    public ISyncTexts Sync => EnglishSyncTexts.Instance;

    public string EnterAmount => "Enter Amount...";

    public string AmountTooHigh => "Amount too high";

    public string AmountError => "Amount Error";

    public string CopyResult => "Copy Result";

    public string CopyRate => "Copy Rate";

    public string CopyIsoCode => "Copy ISO Code";

    public string SupportedCurrencies => "Supported Currencies";

    public string CurrenciesHeaderTitle => "Code";

    public string CurrenciesHeaderSubtitle => "Name · Symbol";

    public string Settings => "Settings";

    public string SettingsDefaultFrom => "Default 'From' Currency";

    public string SettingsDefaultTo => "Default 'To' Currency";

    public string SettingsCopySeparator => "Decimal separator in copies";

    public string SettingsCopySeparatorAutomatic => "Automatic (from language)";

    public string SettingsCopySeparatorPeriod => "Period (1234.56)";

    public string SettingsCopySeparatorComma => "Comma (1234,56)";

    public string SaveSettings => "Save Settings";

    public string DesktopApp => "Desktop App";

    public string RefreshRates => "Refresh rates";

    public string Placeholder => "Amount and currencies (e.g. 100 usd to eur, 1 btc)";

    public string Favorites => "Favorites";

    public string FavoritesTopLevelTitle => "xRate favorites";

    public string FavoritesPlaceholder => "Amount, optionally a currency (e.g. 250 gbp)";

    public string FavoritesEmpty => "No favorites yet";

    public string FavoritesOpenAppHint => "Open xRate to manage favorites";

    public string FavoriteSourceSubtitle => "Favorites source currency";

    public string CopyWithCode => "Copy with code";

    public string CopyRawValue => "Copy raw value";

    public string CopyName => "Copy name";

    public string OpenInXRate => "Open in xRate";

    public string AddToFavorites => "Add to favorites";

    public string RemoveFromFavorites => "Remove from favorites";

    public string FavoriteAdded(string code) => $"{code} added to favorites";

    public string FavoriteRemoved(string code) => $"{code} removed from favorites";

    public string FavoritesFull(int max) => $"Favorites are full ({max})";

    public string FavoritesUnavailable => "Favorites unavailable — open xRate first";

    public string UnknownCurrency(string word) => $"Unknown currency “{word}”";

    public string AmbiguousCurrency(string word) => $"“{word}” is ambiguous — use a currency code";

    public string DivisionByZero => "Can't divide by zero";

    public string MissingRate(string code) => $"No rate available for {code}";

    public string MissingTarget => "Add a target currency (e.g. to eur)";

    public string TotalSubtitle => "Total";

    public string SectionFiat => "Fiat";

    public string SectionMetals => "Metals";

    public string SectionCrypto => "Crypto";

    public string TagFavorite => "Favorite";

    public string TagSource => "Source";

    public string FallbackSubtitle => "xRate conversion";

    // ---------- Fees, custom rates and dated rates ----------

    public string TagFee(string percent) => $"incl. {percent}% fee";

    public string TagCustomRate => "custom rate";

    public string TagRateOf(string date) => $"rate of {date}";

    public string RatesOf(string date) => $"Rates of {date}";

    public string DateInFuture => "Date is in the future";

    public string NoRatesBefore => "No rates before Jan 4, 1999";

    public string NoRateForOn(string code, string date) => $"No rate for {code} on {date}";

    public string InvalidDate => "Invalid date";

    public string PastDatesNotSupported => "Past dates aren't supported here";

    // ---------- Zoom, Compare, settings form and toasts ----------

    public string MainCommandSubtitle => "Convert currencies, metals and crypto";

    public string FavoritesCommandSubtitle => "Convert an amount into all your favorites";

    public string SettingsSaved => "Settings saved";

    public string SettingsSaveFailed => "Couldn't save settings";

    public string AppNotInstalled => "xRate isn't installed. Opening the Microsoft Store…";

    public string FavoriteIsSource(string code) => $"{code} is the favorites source currency";

    public string FavoriteInvalidCode(string code) => $"“{code}” isn't a valid currency code";

    public string RefreshFailed => "Couldn't refresh rates";

    public string DidYouMean(string candidates) => $"Did you mean {candidates}?";

    public string CommandFailed => "Something went wrong. Please try again.";

    // ---------- Extension pages and actions ----------

    public string TagWeekChange(string change) => $"{change}% 7d";

    public string ChangePercent(string change) => $"{change}%";

    public string History => "History";

    public string RangeWeek => "1 week";

    public string RangeMonth => "1 month";

    public string RangeThreeMonths => "3 months";

    public string RangeYear => "1 year";

    public string RangeFiveYears => "5 years";

    public string RangeMax => "Maximum";

    public string RangeSince(string date) => $"Since {date}";

    public string HistoryStats(string low, string high, string average) => $"Low {low} · High {high} · Avg {average}";

    public string CopyAsCsv => "Copy as CSV";

    public string HistoryLoading => "Loading history…";

    public string HistoryUnavailable => "History unavailable";

    public string LoadingRates => "Loading rates…";

    public string SwapCurrencies => "Swap currencies";

    public string MoveUp => "Move up";

    public string MoveDown => "Move down";

    public string RecentConversions => "Recent conversions";

    public string NoConversionsYet => "No conversions yet";

    public string RateAlerts => "Rate alerts";

    public string NoAlerts => "No alerts yet";

    public string AlertAbove(string pair, string threshold) => $"{pair} above {threshold}";

    public string AlertBelow(string pair, string threshold) => $"{pair} below {threshold}";

    public string AlertActive => "active";

    public string AlertOff => "off";

    public string AlertReachedOn(string date) => $"reached on {date}";

    public string AlertCurrentRate(string rate) => $"Current rate: {rate}";

    public string CreateAlertInXRate => "Create an alert in xRate";

    public string ConvertClipboard => "Convert clipboard";

    public string NothingToConvert => "Nothing to convert";

    public string ClipboardNoAmount => "The clipboard doesn't contain an amount.";

    public string Fees => "Fees";

    public string FeePreset => "Preset";

    public string FeePresetNone => "None";

    public string FeePresetBank => "Bank";

    public string FeePresetCustom => "Custom";

    public string FeePresetOption(string name, string percent) => $"{name} ({percent}%)";

    public string FeeCustomPercent => "Custom fee (%)";

    public string SaveFee => "Save fee";

    public string FeeSaved => "Fee saved";

    public string FeeSaveFailed => "Couldn't save the fee";

    public string FeeInvalid(string min, string max) => $"Enter a fee between {min}% and {max}%";

    public string FeeUnavailable => "Fees unavailable — open xRate first";

    public string StaleRatesRefreshing(string age) => $"Cached {age} · updating…";

    public string SectionFavorites => "Favorites";

    public string SectionExamples => "Examples";

    public string SectionTools => "Tools";

    public string SectionConversions => "Conversions";

    public string SectionOtherReading => "Other reading";

    public string ExampleSeveralTargets => "Convert to several currencies";

    public string ExampleAddAmounts => "Add amounts in different currencies";

    public string ExamplePastDate => "Use the rate of a past date";

    public string OtherReading(string reading) => $"Other reading: {reading}";

    public string TagCorrection(string typed, string code) => $"{typed} → {code}";

    public string DetailsRate => "Rate";

    public string DetailsInverse => "Inverse rate";

    public string DetailsSource => "Source";

    public string DetailsUpdated => "Updated";

    public string DetailsOutOfDate => "Out of date";

    public string DetailsLastDays(int days) => $"Last {days} days";

    public string DetailsLow(string rate) => $"Low {rate}";

    public string DetailsHigh(string rate) => $"High {rate}";

    public string DetailsAmounts => "Amounts";

    public string DetailsBeforeFees => "Before fees";

    public string DetailsAfterFees => "After fees";

    public string DetailsAfterFeesValue(string amount, string percent) => $"{amount} ({percent}% fee)";

    public string FallbackExtraTarget(int position) => $"Conversion to target {position}";

    public string CopySentence => "Copy sentence";

    public string CopyReceipt => "Copy receipt";

    public string CreateAlert => "Create alert";

    public string CopiedToClipboard => "Copied to clipboard";

    public string FilterAll => "All";

    public string FavoritesEmptyHint => "Add currencies from the catalog or from any result";

    public string AlertsEmptyHint => "Get notified when a rate crosses a threshold";

    public string ConversionsEmptyHint => "Your conversions in xRate and in the palette appear here";

    public string StartConverting => "Convert an amount";

    public string HistoryEmptyHint => "Check your connection, then refresh the rates";

    public string ExampleQuerySeveralTargets => "250 eur to usd, gbp, jpy";

    public string ExampleQueryAddAmounts => "100 usd + 50 eur in gbp";

    public string ExampleQueryPastDate => "100 usd to eur on 2024-03-01";

    public string DockBandTitle => "Currency ticker";

    public string BankMarkupTitle(string rate, string gap) => $"Bank rate {rate} · {gap}";

    public string BankMarkupBelowMarket(string percent) => $"{percent}% below market";

    public string BankMarkupAboveMarket(string percent) => $"{percent}% above market";

    public string BankMarkupAtMarket => "same as market";

    public string BankMarkupMarket(string rate) => $"Market {rate}";

    public string BankMarkupCost(string amount) => $"costs you {amount}";

    public string BankMarkupSaving(string amount) => $"saves you {amount}";

    public string Undo => "Undo";

    public string FavoriteRestored(string code) => $"Restored {code}";

    public string RefreshingRates => "Refreshing rates…";

    public string PairNames(string source, string target) => $"{source} to {target}";

    public string CopyRawRate => "Copy raw rate";

    public string ToolFavoritesSubtitle => "Choose and reorder your currencies";

    public string ToolClipboardSubtitle => "Convert the amount you copied";

    public string ToolRecentConversionsSubtitle => "Your last conversions";

    public string ToolRateAlertsSubtitle => "Get notified when a rate moves";

    public string ToolFeesSubtitle => "Card and bank fees";

    public string DetailsConvertedTo(string amount, string currency) => $"{amount} converted to {currency}";

    public string DetailsLowHeader => "Low";

    public string DetailsHighHeader => "High";

    public string DetailsChangeHeader => "Change";

    public string DetailsWindowShort(int days) => $"{days}d";

    public string DetailsHeroPeriod(string pair, int days) => $"{pair} · {days} days";
}
