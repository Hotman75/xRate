using xRate.Core.Charting;
using xRate.Core.History;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Tests.Text.Resources;

/// <summary>
/// Calls every member of <see cref="IAppTexts"/> (and of its <see cref="IAppTexts.Sync"/>): every enum value,
/// counts 0, 1, 2 and 5, fixed sample arguments. Shared entry point for the comparison tests
/// (English equality here, placeholder and fallback checks of the localization tests, 8.3): give it a
/// <c>ResourceAppTexts</c> on any <c>IStringSource</c>.
/// </summary>
public static class AppTextsExercise
{
    /// <summary>Counts used for the plural members.</summary>
    public static IReadOnlyList<int> Counts { get; } = [0, 1, 2, 5];

    /// <summary>(member label, value) for every member call, in a stable order.</summary>
    public static IReadOnlyList<(string Member, string Value)> CallAll(IAppTexts t)
    {
        ArgumentNullException.ThrowIfNull(t);
        var r = new List<(string, string)>();
        void Add(string member, string value) => r.Add((member, value));

        // Board
        Add(nameof(t.Copied), t.Copied);
        Add(nameof(t.AmountIn), t.AmountIn("USD"));
        Add(nameof(t.ComputedAmount), t.ComputedAmount("190.00", "EUR"));
        Add(nameof(t.AmountEquals), t.AmountEquals("100", "USD", "91.17", "EUR"));
        Add(nameof(t.InvalidAmount), t.InvalidAmount);
        Add(nameof(t.DivisionByZero), t.DivisionByZero);
        Add(nameof(t.InvalidExpression), t.InvalidExpression);
        Add(nameof(t.AmountTooHigh), t.AmountTooHigh);
        Add(nameof(t.EditAmount), t.EditAmount);
        Add(nameof(t.CopyAmount), t.CopyAmount);
        Add(nameof(t.CopyAmountWithCode), t.CopyAmountWithCode);
        Add(nameof(t.CopyRate), t.CopyRate);
        Add(nameof(t.FromCode), t.FromCode("USD"));
        Add(nameof(t.ClickToEditAmount), t.ClickToEditAmount);
        Add(nameof(t.SetDefaultPair), t.SetDefaultPair);
        Add(nameof(t.ResetDefaultPair), t.ResetDefaultPair);
        Add(nameof(t.DefaultPairSaved), t.DefaultPairSaved("EUR", "USD"));
        Add(nameof(t.DefaultPairRestored), t.DefaultPairRestored("EUR", "USD"));
        Add(nameof(t.DefaultPairFavoritesFull), t.DefaultPairFavoritesFull);

        // Favorites
        Add(nameof(t.FavoritesHeader), t.FavoritesHeader);
        foreach (int n in Counts)
        {
            Add($"{nameof(t.FavoritesCount)}({n})", t.FavoritesCount(n));
            Add($"{nameof(t.FavoritesCountAccessible)}({n})", t.FavoritesCountAccessible(n));
            Add($"{nameof(t.FavoritesLimitReached)}({n})", t.FavoritesLimitReached(n));
            Add($"{nameof(t.AlertToastSummary)}({n})", t.AlertToastSummary(n));
        }
        Add(nameof(t.NoFavoritesTitle), t.NoFavoritesTitle);
        Add(nameof(t.NoFavoritesHelp), t.NoFavoritesHelp);
        Add(nameof(t.FavoriteRowAccessibleName), t.FavoriteRowAccessibleName("USD", "US Dollar", "108.12", "up 0.4 %"));
        Add(nameof(t.FavoriteRowAccessibleName) + "(null)", t.FavoriteRowAccessibleName("USD", "US Dollar", "108.12", null));
        foreach (var direction in Enum.GetValues<TrendDirection>())
        {
            Add($"{nameof(t.ChangeAccessible)}({direction})", t.ChangeAccessible(direction, "0.4 %"));
        }
        foreach (var period in Enum.GetValues<TrendPeriod>())
        {
            Add($"{nameof(t.TrendChangeOver)}({period})", t.TrendChangeOver("up 0.4 %", period));
        }
        Add(nameof(t.CopyAmountIn), t.CopyAmountIn("USD"));
        Add(nameof(t.MoveUp), t.MoveUp);
        Add(nameof(t.MoveDown), t.MoveDown);
        Add(nameof(t.Remove), t.Remove);

        // Chart
        Add(nameof(t.HistoryChartName), t.HistoryChartName("EUR", "USD"));
        foreach (var range in Enum.GetValues<HistoryRange>())
        {
            Add($"{nameof(t.RangeShortLabel)}({range})", t.RangeShortLabel(range));
            Add($"{nameof(t.RangeAccessibleName)}({range})", t.RangeAccessibleName(range));
        }
        Add(nameof(t.ShowChart), t.ShowChart);
        Add(nameof(t.HideChart), t.HideChart);
        Add(nameof(t.HistoryUnavailable), t.HistoryUnavailable);
        Add(nameof(t.ChartCustomRange), t.ChartCustomRange);
        Add(nameof(t.ChartFrom), t.ChartFrom);
        Add(nameof(t.ChartTo), t.ChartTo);
        Add(nameof(t.ChartApply), t.ChartApply);
        Add(nameof(t.ChartLow), t.ChartLow);
        Add(nameof(t.ChartHigh), t.ChartHigh);
        Add(nameof(t.ChartAverage), t.ChartAverage);
        Add(nameof(t.ExportCsv), t.ExportCsv);
        Add(nameof(t.Saved), t.Saved);
        // Zoom and Compare mode
        Add(nameof(t.ChartResetZoom), t.ChartResetZoom);
        Add(nameof(t.ChartZoomShowing), t.ChartZoomShowing("12 Nov", "3 Dec 2026"));
        Add(nameof(t.ChartZoomReset), t.ChartZoomReset);
        Add(nameof(t.ChartCompare), t.ChartCompare);
        Add(nameof(t.CompareSeriesFrom), t.CompareSeriesFrom("Mar 2021"));
        Add(nameof(t.CompareSeriesUnavailable), t.CompareSeriesUnavailable);
        foreach (int n in Counts) Add($"{nameof(t.CompareLimitHint)}({n})", t.CompareLimitHint(n));
        Add(nameof(t.CompareLastCurveHint), t.CompareLastCurveHint);

        // Shell
        Add(nameof(t.CompactMode), t.CompactMode);
        Add(nameof(t.CompactPinOnTop), t.CompactPinOnTop);
        Add(nameof(t.CompactUnpin), t.CompactUnpin);
        Add(nameof(t.CompactExpand), t.CompactExpand);
        Add(nameof(t.CompactClose), t.CompactClose);
        Add(nameof(t.TrayOpen), t.TrayOpen);
        Add(nameof(t.TrayQuit), t.TrayQuit);
        Add(nameof(t.TrayToolTip), t.TrayToolTip);
        Add(nameof(t.HotkeyStatusRegistered), t.HotkeyStatusRegistered);
        Add(nameof(t.HotkeyStatusConflict), t.HotkeyStatusConflict);
        Add(nameof(t.HotkeyStatusSiblingConflict), t.HotkeyStatusSiblingConflict);
        Add(nameof(t.HotkeyStatusFailed), t.HotkeyStatusFailed);
        Add(nameof(t.HotkeyStatusOff), t.HotkeyStatusOff);
        foreach (var modifier in Enum.GetValues<HotkeyModifiers>())
        {
            Add($"{nameof(t.ModifierKeyName)}({modifier})", t.ModifierKeyName(modifier));
        }
        Add(nameof(t.WelcomeTitle), t.WelcomeTitle);
        Add(nameof(t.WelcomeMessage), t.WelcomeMessage);
        Add(nameof(t.WelcomeStayInTray), t.WelcomeStayInTray);
        Add(nameof(t.WelcomeGetStarted), t.WelcomeGetStarted);
        Add(nameof(t.WelcomeSkip), t.WelcomeSkip);
        Add(nameof(t.RatingTitle), t.RatingTitle);
        Add(nameof(t.RatingMessage), t.RatingMessage);
        Add(nameof(t.RatingRateNow), t.RatingRateNow);
        Add(nameof(t.RatingLater), t.RatingLater);
        Add(nameof(t.WidgetEquals), t.WidgetEquals);
        Add(nameof(t.WidgetEmpty), t.WidgetEmpty);
        Add(nameof(t.WidgetRefresh), t.WidgetRefresh);
        Add(nameof(t.WidgetSwap), t.WidgetSwap);
        Add(nameof(t.WidgetNext), t.WidgetNext);
        Add(nameof(t.JumpListCompactWindow), t.JumpListCompactWindow);
        Add(nameof(t.JumpListQuickConvert), t.JumpListQuickConvert);
        Add(nameof(t.JumpListConvertClipboard), t.JumpListConvertClipboard);
        Add(nameof(t.QuickConvert), t.QuickConvert);
        Add(nameof(t.TrayOfflineRatesFrom), t.TrayOfflineRatesFrom("Jan 4, 2026"));
        Add(nameof(t.BackupHeader), t.BackupHeader);
        Add(nameof(t.ExportSettings), t.ExportSettings);
        Add(nameof(t.ImportSettings), t.ImportSettings);
        Add(nameof(t.SettingsImported), t.SettingsImported);
        Add(nameof(t.BackupImportFailed), t.BackupImportFailed);
        Add(nameof(t.BackupImportPartial), t.BackupImportPartial);
        Add(nameof(t.BackupExportFailed), t.BackupExportFailed);
        Add(nameof(t.LanguageSystemDefault), t.LanguageSystemDefault);
        Add(nameof(t.LanguageRestartRequired), t.LanguageRestartRequired);
        // Start with Windows
        Add(nameof(t.StartWithWindows), t.StartWithWindows);
        Add(nameof(t.StartupDisabledByUser), t.StartupDisabledByUser);
        Add(nameof(t.StartupManagedByPolicy), t.StartupManagedByPolicy);
        Add(nameof(t.OpenWindowsSettings), t.OpenWindowsSettings);
        Add(nameof(t.StartupStayInTrayHint), t.StartupStayInTrayHint);

        // Alerts
        Add(nameof(t.AlertEditorTitle), t.AlertEditorTitle("EUR", "USD"));
        Add(nameof(t.AlertSummaryAbove), t.AlertSummaryAbove("EUR/USD", "1.10"));
        Add(nameof(t.AlertSummaryBelow), t.AlertSummaryBelow("EUR/USD", "1.10"));
        Add(nameof(t.AlertCurrentRate), t.AlertCurrentRate("EUR", "1.08", "USD"));
        Add(nameof(t.AlertHintAlreadyAbove), t.AlertHintAlreadyAbove);
        Add(nameof(t.AlertHintAlreadyBelow), t.AlertHintAlreadyBelow);
        Add(nameof(t.AlertStatusActive), t.AlertStatusActive);
        Add(nameof(t.AlertStatusOff), t.AlertStatusOff);
        Add(nameof(t.AlertStatusReached), t.AlertStatusReached("Jan 4, 2026"));
        Add(nameof(t.AlertErrorThreshold), t.AlertErrorThreshold);
        Add(nameof(t.AlertErrorTooMany), t.AlertErrorTooMany);
        Add(nameof(t.AlertErrorSameCurrency), t.AlertErrorSameCurrency);
        Add(nameof(t.AlertErrorSaveFailed), t.AlertErrorSaveFailed);
        Add(nameof(t.AlertSaved), t.AlertSaved);
        Add(nameof(t.AlertDeleted), t.AlertDeleted);
        Add(nameof(t.AlertsBackgroundOff), t.AlertsBackgroundOff);
        Add(nameof(t.AlertsNotificationsOff), t.AlertsNotificationsOff);
        Add(nameof(t.AlertItemName), t.AlertItemName("EUR/USD above 1.10", "Active"));
        Add(nameof(t.AlertEditName), t.AlertEditName("EUR/USD above 1.10"));
        Add(nameof(t.AlertDeleteName), t.AlertDeleteName("EUR/USD above 1.10"));
        Add(nameof(t.AlertToggleName), t.AlertToggleName("EUR/USD above 1.10"));
        Add(nameof(t.AlertToastTitleAbove), t.AlertToastTitleAbove("EUR/USD", "1.10"));
        Add(nameof(t.AlertToastTitleBelow), t.AlertToastTitleBelow("EUR/USD", "1.10"));
        Add(nameof(t.AlertToastBody), t.AlertToastBody("EUR", "1.08", "USD"));

        // Conversions
        Add(nameof(t.FeesAndCustomRates), t.FeesAndCustomRates);
        Add(nameof(t.FeesHeader), t.FeesHeader);
        Add(nameof(t.Fee), t.Fee);
        Add(nameof(t.FeePresetLabel), t.FeePresetLabel);
        foreach (var preset in Enum.GetValues<FeePreset>())
        {
            Add($"{nameof(t.FeePresetName)}({preset})", t.FeePresetName(preset));
        }
        Add(nameof(t.FeeHint), t.FeeHint);
        Add(nameof(t.BankCheckHeader), t.BankCheckHeader);
        Add(nameof(t.BankCheckPaid), t.BankCheckPaid);
        Add(nameof(t.BankCheckReceived), t.BankCheckReceived);
        Add(nameof(t.BankCheckHint), t.BankCheckHint);
        Add(nameof(t.BankCheckNoRate), t.BankCheckNoRate);
        Add(nameof(t.BankCheckApply), t.BankCheckApply);
        Add(nameof(t.BankCheckRate), t.BankCheckRate("1 EUR = 1.0714 USD", "1.1% below market"));
        Add(nameof(t.BankCheckBelowMarket), t.BankCheckBelowMarket("1.1"));
        Add(nameof(t.BankCheckAboveMarket), t.BankCheckAboveMarket("0.3"));
        Add(nameof(t.BankCheckAtMarket), t.BankCheckAtMarket);
        Add(nameof(t.BankCheckMarket), t.BankCheckMarket("1.0834"));
        Add(nameof(t.BankCheckCost), t.BankCheckCost("1.24 EUR"));
        Add(nameof(t.BankCheckSaving), t.BankCheckSaving("0.40 EUR"));
        Add(nameof(t.FeePill), t.FeePill("2.5"));
        Add(nameof(t.IncludingFee), t.IncludingFee("2.5"));
        Add(nameof(t.SetCustomRate), t.SetCustomRate);
        Add(nameof(t.UseMarketRate), t.UseMarketRate);
        Add(nameof(t.CustomRateTag), t.CustomRateTag);
        Add(nameof(t.ConvertAtPastDate), t.ConvertAtPastDate);
        Add(nameof(t.RatesOf), t.RatesOf("Jan 4, 2026"));
        Add(nameof(t.RateOf), t.RateOf("Jan 2, 2026"));
        Add(nameof(t.DateInFuture), t.DateInFuture);
        Add(nameof(t.NoRatesBefore), t.NoRatesBefore);
        Add(nameof(t.NoRateForOn), t.NoRateForOn("BGN", "Jan 4, 2026"));
        Add(nameof(t.InvalidDate), t.InvalidDate);
        Add(nameof(t.ClipboardShortcut), t.ClipboardShortcut);
        Add(nameof(t.ClipboardCopyResult), t.ClipboardCopyResult);
        Add(nameof(t.ClipboardUseSelection), t.ClipboardUseSelection);
        Add(nameof(t.QuickConvertShortcut), t.QuickConvertShortcut);
        Add(nameof(t.QuickConvertShortcutDescription), t.QuickConvertShortcutDescription);
        Add(nameof(t.NothingToConvert), t.NothingToConvert);
        Add(nameof(t.ClipboardNoAmount), t.ClipboardNoAmount);
        Add(nameof(t.RateOnDate), t.RateOnDate("1.08", "Jan 4, 2026"));
        Add(nameof(t.HistoryRate), t.HistoryRate("1.08"));
        Add(nameof(t.HistoryHeader), t.HistoryHeader);
        Add(nameof(t.NoConversionsYet), t.NoConversionsYet);
        Add(nameof(t.CopyResult), t.CopyResult);
        Add(nameof(t.CopyReceipt), t.CopyReceipt);
        Add(nameof(t.ClearHistory), t.ClearHistory);
        Add(nameof(t.KeepConversionHistory), t.KeepConversionHistory);

        foreach (var (member, value) in SyncTextsExercise.CallAll(t.Sync))
        {
            Add(nameof(t.Sync) + "." + member, value);
        }
        return r;
    }
}
