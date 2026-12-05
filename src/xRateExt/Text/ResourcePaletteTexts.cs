using System.Globalization;
using xRate.Core.Parsing;
using xRate.Core.Text;
using xRate.Presentation.Conversions;
using xRate.Presentation.Palette;
using xRateExt.Helpers;

namespace xRateExt.Text;

/// <summary>
/// Palette texts read from the extension resources (one key per member), falling back to
/// <see cref="EnglishPaletteTexts"/> when a key is missing.
/// </summary>
internal sealed class ResourcePaletteTexts : IPaletteTexts
{
    public static ResourcePaletteTexts Instance { get; } = new();

    private static EnglishPaletteTexts English => EnglishPaletteTexts.Instance;

    public ISyncTexts Sync => ResourceSyncTexts.Instance;

    public string EnterAmount => Loc.Get("EnterAmount", English.EnterAmount);

    public string AmountTooHigh => Loc.Get("AmountTooHigh", English.AmountTooHigh);

    public string AmountError => Loc.Get("AmountError", English.AmountError);

    public string CopyResult => Loc.Get("CopyResult", English.CopyResult);

    public string CopyRate => Loc.Get("CopyRate", English.CopyRate);

    public string CopyIsoCode => Loc.Get("CopyIsoCode", English.CopyIsoCode);

    public string SupportedCurrencies => Loc.Get("SupportedCurrencies", English.SupportedCurrencies);

    public string CurrenciesHeaderTitle => Loc.Get("CurrenciesHeaderTitle", English.CurrenciesHeaderTitle);

    public string CurrenciesHeaderSubtitle => Loc.Get("CurrenciesHeaderSubtitle", English.CurrenciesHeaderSubtitle);

    public string Settings => Loc.Get("Settings", English.Settings);

    public string SettingsDefaultFrom => Loc.Get("SettingsDefaultFrom", English.SettingsDefaultFrom);

    public string SettingsDefaultTo => Loc.Get("SettingsDefaultTo", English.SettingsDefaultTo);

    public string SettingsCopySeparator => Loc.Get("SettingsCopySeparator", English.SettingsCopySeparator);

    public string SettingsCopySeparatorAutomatic => Loc.Get("SettingsCopySeparatorAutomatic", English.SettingsCopySeparatorAutomatic);

    public string SettingsCopySeparatorPeriod => Loc.Get("SettingsCopySeparatorPeriod", English.SettingsCopySeparatorPeriod);

    public string SettingsCopySeparatorComma => Loc.Get("SettingsCopySeparatorComma", English.SettingsCopySeparatorComma);

    public string SaveSettings => Loc.Get("SaveSettings", English.SaveSettings);

    public string DesktopApp => Loc.Get("DesktopApp", English.DesktopApp);

    public string RefreshRates => Loc.Get("RefreshRates", English.RefreshRates);

    public string Placeholder => Loc.Get("Placeholder", English.Placeholder);

    public string Favorites => Loc.Get("Favorites", English.Favorites);

    public string FavoritesTopLevelTitle => Loc.Get("FavoritesTopLevelTitle", English.FavoritesTopLevelTitle);

    public string FavoritesPlaceholder => Loc.Get("FavoritesPlaceholder", English.FavoritesPlaceholder);

    public string FavoritesEmpty => Loc.Get("FavoritesEmpty", English.FavoritesEmpty);

    public string FavoritesOpenAppHint => Loc.Get("FavoritesOpenAppHint", English.FavoritesOpenAppHint);

    public string FavoriteSourceSubtitle => Loc.Get("FavoriteSourceSubtitle", English.FavoriteSourceSubtitle);

    public string CopyWithCode => Loc.Get("CopyWithCode", English.CopyWithCode);

    public string CopyRawValue => Loc.Get("CopyRawValue", English.CopyRawValue);

    public string CopyName => Loc.Get("CopyName", English.CopyName);

    public string OpenInXRate => Loc.Get("OpenInXRate", English.OpenInXRate);

    public string AddToFavorites => Loc.Get("AddToFavorites", English.AddToFavorites);

    public string RemoveFromFavorites => Loc.Get("RemoveFromFavorites", English.RemoveFromFavorites);

    public string FavoritesUnavailable => Loc.Get("FavoritesUnavailable", English.FavoritesUnavailable);

    public string DivisionByZero => Loc.Get("DivisionByZero", English.DivisionByZero);

    public string MissingTarget => Loc.Get("MissingTarget", English.MissingTarget);

    public string TotalSubtitle => Loc.Get("TotalSubtitle", English.TotalSubtitle);

    public string SectionFiat => Loc.Get("SectionFiat", English.SectionFiat);

    public string SectionMetals => Loc.Get("SectionMetals", English.SectionMetals);

    public string SectionCrypto => Loc.Get("SectionCrypto", English.SectionCrypto);

    public string TagFavorite => Loc.Get("TagFavorite", English.TagFavorite);

    public string TagSource => Loc.Get("TagSource", English.TagSource);

    public string FallbackSubtitle => Loc.Get("FallbackSubtitle", English.FallbackSubtitle);

    public string FavoriteAdded(string code) => ResourceFormat.Get("FavoriteAdded", () => English.FavoriteAdded(code), code);

    public string FavoriteRemoved(string code) => ResourceFormat.Get("FavoriteRemoved", () => English.FavoriteRemoved(code), code);

    public string UnknownCurrency(string word) => ResourceFormat.Get("UnknownCurrency", () => English.UnknownCurrency(word), word);

    public string AmbiguousCurrency(string word) => ResourceFormat.Get("AmbiguousCurrency", () => English.AmbiguousCurrency(word), word);

    public string MissingRate(string code) => ResourceFormat.Get("MissingRate", () => English.MissingRate(code), code);

    public string PendingConversion(string amount, string source, string target) =>
        ResourceFormat.Get(
            "PendingConversion", () => ((IPaletteTexts)English).PendingConversion(amount, source, target), amount, source, target);

    public string FavoritesFull(int max) =>
        ResourceFormat.Get("FavoritesFull", () => English.FavoritesFull(max), max.ToString(System.Globalization.CultureInfo.CurrentCulture));

    // ---------- Fee, custom rates, past date ----------

    public string TagCustomRate => Loc.Get("TagCustomRate", English.TagCustomRate);

    public string DateInFuture => Loc.Get("DateInFuture", English.DateInFuture);

    /// <summary>Template "No rates before {0}" with the first date of rates, formatted as in the app (Windows culture).</summary>
    public string NoRatesBefore =>
        ResourceFormat.Get(
            "NoRatesBefore", () => English.NoRatesBefore,
            ConversionDateFormatter.LongDate(QueryDateParser.MinDate, CultureInfo.CurrentCulture));

    public string InvalidDate => Loc.Get("InvalidDate", English.InvalidDate);

    public string PastDatesNotSupported => Loc.Get("PastDatesNotSupported", English.PastDatesNotSupported);

    public string TagFee(string percent) => ResourceFormat.Get("TagFee", () => English.TagFee(percent), percent);

    public string TagRateOf(string date) => ResourceFormat.Get("TagRateOf", () => English.TagRateOf(date), date);

    public string RatesOf(string date) => ResourceFormat.Get("RatesOf", () => English.RatesOf(date), date);

    public string NoRateForOn(string code, string date) =>
        ResourceFormat.Get("NoRateForOn", () => English.NoRateForOn(code, date), code, date);

    // ---------- Phase 11: subtitles, settings, app absent, favorite refused, refresh, ambiguity ----------

    public string MainCommandSubtitle => Loc.Get("MainCommandSubtitle", English.MainCommandSubtitle);

    public string FavoritesCommandSubtitle => Loc.Get("FavoritesCommandSubtitle", English.FavoritesCommandSubtitle);

    public string SettingsSaved => Loc.Get("SettingsSaved", English.SettingsSaved);

    public string SettingsSaveFailed => Loc.Get("SettingsSaveFailed", English.SettingsSaveFailed);

    public string AppNotInstalled => Loc.Get("AppNotInstalled", English.AppNotInstalled);

    public string RefreshFailed => Loc.Get("RefreshFailed", English.RefreshFailed);

    public string FavoriteIsSource(string code) =>
        ResourceFormat.Get("FavoriteIsSource", () => English.FavoriteIsSource(code), code);

    public string FavoriteInvalidCode(string code) =>
        ResourceFormat.Get("FavoriteInvalidCode", () => English.FavoriteInvalidCode(code), code);

    public string DidYouMean(string candidates) =>
        ResourceFormat.Get("DidYouMean", () => English.DidYouMean(candidates), candidates);

    public string CommandFailed => Loc.Get("CommandFailed", English.CommandFailed);

    // ---------- 7-day trend, history, swap, move, recent conversions, alerts, clipboard, fees ----------

    public string TagWeekChange(string change) => ResourceFormat.Get("TagWeekChange", () => English.TagWeekChange(change), change);

    public string ChangePercent(string change) => ResourceFormat.Get("ChangePercent", () => English.ChangePercent(change), change);

    public string History => Loc.Get("History", English.History);

    public string RangeWeek => Loc.Get("RangeWeek", English.RangeWeek);

    public string RangeMonth => Loc.Get("RangeMonth", English.RangeMonth);

    public string RangeThreeMonths => Loc.Get("RangeThreeMonths", English.RangeThreeMonths);

    public string RangeYear => Loc.Get("RangeYear", English.RangeYear);

    public string RangeFiveYears => Loc.Get("RangeFiveYears", English.RangeFiveYears);

    public string RangeMax => Loc.Get("RangeMax", English.RangeMax);

    public string RangeSince(string date) => ResourceFormat.Get("RangeSince", () => English.RangeSince(date), date);

    public string HistoryStats(string low, string high, string average) =>
        ResourceFormat.Get("HistoryStats", () => English.HistoryStats(low, high, average), low, high, average);

    public string CopyAsCsv => Loc.Get("CopyAsCsv", English.CopyAsCsv);

    public string HistoryLoading => Loc.Get("HistoryLoading", English.HistoryLoading);

    public string HistoryUnavailable => Loc.Get("HistoryUnavailable", English.HistoryUnavailable);

    public string LoadingRates => Loc.Get("LoadingRates", English.LoadingRates);

    public string SwapCurrencies => Loc.Get("SwapCurrencies", English.SwapCurrencies);

    public string MoveUp => Loc.Get("MoveUp", English.MoveUp);

    public string MoveDown => Loc.Get("MoveDown", English.MoveDown);

    public string RecentConversions => Loc.Get("RecentConversions", English.RecentConversions);

    public string NoConversionsYet => Loc.Get("NoConversionsYet", English.NoConversionsYet);

    public string RateAlerts => Loc.Get("RateAlerts", English.RateAlerts);

    public string NoAlerts => Loc.Get("NoAlerts", English.NoAlerts);

    public string AlertAbove(string pair, string threshold) =>
        ResourceFormat.Get("AlertAbove", () => English.AlertAbove(pair, threshold), pair, threshold);

    public string AlertBelow(string pair, string threshold) =>
        ResourceFormat.Get("AlertBelow", () => English.AlertBelow(pair, threshold), pair, threshold);

    public string AlertActive => Loc.Get("AlertActive", English.AlertActive);

    public string AlertOff => Loc.Get("AlertOff", English.AlertOff);

    public string AlertReachedOn(string date) => ResourceFormat.Get("AlertReachedOn", () => English.AlertReachedOn(date), date);

    public string AlertCurrentRate(string rate) => ResourceFormat.Get("AlertCurrentRate", () => English.AlertCurrentRate(rate), rate);

    public string CreateAlertInXRate => Loc.Get("CreateAlertInXRate", English.CreateAlertInXRate);

    public string ConvertClipboard => Loc.Get("ConvertClipboard", English.ConvertClipboard);

    public string NothingToConvert => Loc.Get("NothingToConvert", English.NothingToConvert);

    public string ClipboardNoAmount => Loc.Get("ClipboardNoAmount", English.ClipboardNoAmount);

    public string Fees => Loc.Get("Fees", English.Fees);

    public string FeePreset => Loc.Get("FeePreset", English.FeePreset);

    public string FeePresetNone => Loc.Get("FeePresetNone", English.FeePresetNone);

    public string FeePresetBank => Loc.Get("FeePresetBank", English.FeePresetBank);

    public string FeePresetCustom => Loc.Get("FeePresetCustom", English.FeePresetCustom);

    public string FeePresetOption(string name, string percent) =>
        ResourceFormat.Get("FeePresetOption", () => English.FeePresetOption(name, percent), name, percent);

    public string FeeCustomPercent => Loc.Get("FeeCustomPercent", English.FeeCustomPercent);

    public string SaveFee => Loc.Get("SaveFee", English.SaveFee);

    public string FeeSaved => Loc.Get("FeeSaved", English.FeeSaved);

    public string FeeSaveFailed => Loc.Get("FeeSaveFailed", English.FeeSaveFailed);

    public string FeeInvalid(string min, string max) => ResourceFormat.Get("FeeInvalid", () => English.FeeInvalid(min, max), min, max);

    public string FeeUnavailable => Loc.Get("FeeUnavailable", English.FeeUnavailable);

    public string StaleRatesRefreshing(string age) =>
        ResourceFormat.Get("StaleRatesRefreshing", () => English.StaleRatesRefreshing(age), age);

    public string SectionFavorites => Loc.Get("SectionFavorites", English.SectionFavorites);

    public string SectionExamples => Loc.Get("SectionExamples", English.SectionExamples);

    public string SectionTools => Loc.Get("SectionTools", English.SectionTools);

    public string SectionConversions => Loc.Get("SectionConversions", English.SectionConversions);

    public string SectionOtherReading => Loc.Get("SectionOtherReading", English.SectionOtherReading);

    public string ExampleSeveralTargets => Loc.Get("ExampleSeveralTargets", English.ExampleSeveralTargets);

    public string ExampleAddAmounts => Loc.Get("ExampleAddAmounts", English.ExampleAddAmounts);

    public string ExamplePastDate => Loc.Get("ExamplePastDate", English.ExamplePastDate);

    public string OtherReading(string reading) => ResourceFormat.Get("OtherReading", () => English.OtherReading(reading), reading);

    public string TagCorrection(string typed, string code) => ResourceFormat.Get("TagCorrection", () => English.TagCorrection(typed, code), typed, code);

    public string DetailsRate => Loc.Get("DetailsRate", English.DetailsRate);

    public string DetailsInverse => Loc.Get("DetailsInverse", English.DetailsInverse);

    public string DetailsSource => Loc.Get("DetailsSource", English.DetailsSource);

    public string DetailsUpdated => Loc.Get("DetailsUpdated", English.DetailsUpdated);

    public string DetailsOutOfDate => Loc.Get("DetailsOutOfDate", English.DetailsOutOfDate);

    public string DetailsLastDays(int days) => ResourceFormat.Get("DetailsLastDays", () => English.DetailsLastDays(days), days.ToString(System.Globalization.CultureInfo.CurrentCulture));

    public string DetailsLow(string rate) => ResourceFormat.Get("DetailsLow", () => English.DetailsLow(rate), rate);

    public string DetailsHigh(string rate) => ResourceFormat.Get("DetailsHigh", () => English.DetailsHigh(rate), rate);

    public string DetailsAmounts => Loc.Get("DetailsAmounts", English.DetailsAmounts);

    public string DetailsBeforeFees => Loc.Get("DetailsBeforeFees", English.DetailsBeforeFees);

    public string DetailsAfterFees => Loc.Get("DetailsAfterFees", English.DetailsAfterFees);

    public string DetailsAfterFeesValue(string amount, string percent) => ResourceFormat.Get("DetailsAfterFeesValue", () => English.DetailsAfterFeesValue(amount, percent), amount, percent);

    public string FallbackExtraTarget(int position) => ResourceFormat.Get("FallbackExtraTarget", () => English.FallbackExtraTarget(position), position.ToString(System.Globalization.CultureInfo.CurrentCulture));

    public string CopySentence => Loc.Get("CopySentence", English.CopySentence);

    public string CopyReceipt => Loc.Get("CopyReceipt", English.CopyReceipt);

    public string CreateAlert => Loc.Get("CreateAlert", English.CreateAlert);

    public string CopiedToClipboard => Loc.Get("CopiedToClipboard", English.CopiedToClipboard);

    public string FilterAll => Loc.Get("FilterAll", English.FilterAll);

    public string FavoritesEmptyHint => Loc.Get("FavoritesEmptyHint", English.FavoritesEmptyHint);

    public string AlertsEmptyHint => Loc.Get("AlertsEmptyHint", English.AlertsEmptyHint);

    public string ConversionsEmptyHint => Loc.Get("ConversionsEmptyHint", English.ConversionsEmptyHint);

    public string StartConverting => Loc.Get("StartConverting", English.StartConverting);

    public string HistoryEmptyHint => Loc.Get("HistoryEmptyHint", English.HistoryEmptyHint);

    public string ExampleQuerySeveralTargets => Loc.Get("ExampleQuerySeveralTargets", English.ExampleQuerySeveralTargets);

    public string ExampleQueryAddAmounts => Loc.Get("ExampleQueryAddAmounts", English.ExampleQueryAddAmounts);

    public string ExampleQueryPastDate => Loc.Get("ExampleQueryPastDate", English.ExampleQueryPastDate);

    public string DockBandTitle => Loc.Get("DockBandTitle", English.DockBandTitle);

    public string BankMarkupTitle(string rate, string gap) =>
        ResourceFormat.Get("BankMarkupTitle", () => English.BankMarkupTitle(rate, gap), rate, gap);

    public string BankMarkupBelowMarket(string percent) =>
        ResourceFormat.Get("BankMarkupBelowMarket", () => English.BankMarkupBelowMarket(percent), percent);

    public string BankMarkupAboveMarket(string percent) =>
        ResourceFormat.Get("BankMarkupAboveMarket", () => English.BankMarkupAboveMarket(percent), percent);

    public string BankMarkupAtMarket => Loc.Get("BankMarkupAtMarket", English.BankMarkupAtMarket);

    public string BankMarkupMarket(string rate) =>
        ResourceFormat.Get("BankMarkupMarket", () => English.BankMarkupMarket(rate), rate);

    public string BankMarkupCost(string amount) =>
        ResourceFormat.Get("BankMarkupCost", () => English.BankMarkupCost(amount), amount);

    public string BankMarkupSaving(string amount) =>
        ResourceFormat.Get("BankMarkupSaving", () => English.BankMarkupSaving(amount), amount);

    public string Undo => Loc.Get("Undo", English.Undo);

    public string FavoriteRestored(string code) =>
        ResourceFormat.Get("FavoriteRestored", () => English.FavoriteRestored(code), code);

    public string RefreshingRates => Loc.Get("RefreshingRates", English.RefreshingRates);

    public string PairNames(string source, string target) =>
        ResourceFormat.Get("PairNames", () => English.PairNames(source, target), source, target);

    public string CopyRawRate => Loc.Get("CopyRawRate", English.CopyRawRate);

    public string ToolFavoritesSubtitle => Loc.Get("ToolFavoritesSubtitle", English.ToolFavoritesSubtitle);

    public string ToolClipboardSubtitle => Loc.Get("ToolClipboardSubtitle", English.ToolClipboardSubtitle);

    public string ToolRecentConversionsSubtitle => Loc.Get("ToolRecentConversionsSubtitle", English.ToolRecentConversionsSubtitle);

    public string ToolRateAlertsSubtitle => Loc.Get("ToolRateAlertsSubtitle", English.ToolRateAlertsSubtitle);

    public string ToolFeesSubtitle => Loc.Get("ToolFeesSubtitle", English.ToolFeesSubtitle);

    public string DetailsConvertedTo(string amount, string currency) =>
        ResourceFormat.Get("DetailsConvertedTo", () => English.DetailsConvertedTo(amount, currency), amount, currency);

    public string DetailsLowHeader => Loc.Get("DetailsLowHeader", English.DetailsLowHeader);

    public string DetailsHighHeader => Loc.Get("DetailsHighHeader", English.DetailsHighHeader);

    public string DetailsChangeHeader => Loc.Get("DetailsChangeHeader", English.DetailsChangeHeader);

    public string DetailsWindowShort(int days) =>
        ResourceFormat.Get("DetailsWindowShort", () => English.DetailsWindowShort(days), days.ToString(System.Globalization.CultureInfo.CurrentCulture));

    public string DetailsHeroPeriod(string pair, int days) =>
        ResourceFormat.Get("DetailsHeroPeriod", () => English.DetailsHeroPeriod(pair, days), pair, days.ToString(System.Globalization.CultureInfo.CurrentCulture));
}
