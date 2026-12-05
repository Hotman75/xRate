using xRate.Core.Settings;

namespace xRate.Presentation.Text.Resources;

/// <summary>
/// Compact window, notification area, global shortcut, welcome and rating prompts, widget (phases 4 to 6),
/// Quick convert and settings backup.
/// </summary>
public sealed partial class ResourceAppTexts
{
    public string CompactMode => Text.Get(nameof(CompactMode), _english.CompactMode);

    public string CompactPinOnTop => Text.Get(nameof(CompactPinOnTop), _english.CompactPinOnTop);

    public string CompactUnpin => Text.Get(nameof(CompactUnpin), _english.CompactUnpin);

    public string CompactExpand => Text.Get(nameof(CompactExpand), _english.CompactExpand);

    public string CompactClose => Text.Get(nameof(CompactClose), _english.CompactClose);

    public string TrayOpen => Text.Get(nameof(TrayOpen), _english.TrayOpen);

    public string TrayQuit => Text.Get(nameof(TrayQuit), _english.TrayQuit);

    /// <summary>The brand name: stays in the code (no resw entry).</summary>
    public string TrayToolTip => _english.TrayToolTip;

    public string HotkeyStatusRegistered => Text.Get(nameof(HotkeyStatusRegistered), _english.HotkeyStatusRegistered);

    public string HotkeyStatusConflict => Text.Get(nameof(HotkeyStatusConflict), _english.HotkeyStatusConflict);

    public string HotkeyStatusSiblingConflict =>
        Text.Get(nameof(HotkeyStatusSiblingConflict), _english.HotkeyStatusSiblingConflict);

    public string HotkeyStatusFailed => Text.Get(nameof(HotkeyStatusFailed), _english.HotkeyStatusFailed);

    public string HotkeyStatusOff => Text.Get(nameof(HotkeyStatusOff), _english.HotkeyStatusOff);

    public string ModifierKeyName(HotkeyModifiers modifier)
    {
        string? key = modifier switch
        {
            HotkeyModifiers.Control => "ModifierKeyName_Control",
            HotkeyModifiers.Alt => "ModifierKeyName_Alt",
            HotkeyModifiers.Shift => "ModifierKeyName_Shift",
            HotkeyModifiers.Win => "ModifierKeyName_Win",
            _ => null,   // None or a combination: the fallback decides (empty in English).
        };
        return key is null ? _english.ModifierKeyName(modifier) : Text.Get(key, _english.ModifierKeyName(modifier));
    }

    public string WelcomeTitle => Text.Get(nameof(WelcomeTitle), _english.WelcomeTitle);

    public string WelcomeMessage => Text.Get(nameof(WelcomeMessage), _english.WelcomeMessage);

    public string WelcomeStayInTray => Text.Get(nameof(WelcomeStayInTray), _english.WelcomeStayInTray);

    public string WelcomeGetStarted => Text.Get(nameof(WelcomeGetStarted), _english.WelcomeGetStarted);

    public string WelcomeSkip => Text.Get(nameof(WelcomeSkip), _english.WelcomeSkip);

    public string RatingTitle => Text.Get(nameof(RatingTitle), _english.RatingTitle);

    public string RatingMessage => Text.Get(nameof(RatingMessage), _english.RatingMessage);

    public string RatingRateNow => Text.Get(nameof(RatingRateNow), _english.RatingRateNow);

    public string RatingLater => Text.Get(nameof(RatingLater), _english.RatingLater);

    public string WidgetEquals => Text.Get(nameof(WidgetEquals), _english.WidgetEquals);

    public string WidgetEmpty => Text.Get(nameof(WidgetEmpty), _english.WidgetEmpty);

    public string WidgetRefresh => Text.Get(nameof(WidgetRefresh), _english.WidgetRefresh);

    public string WidgetSwap => Text.Get(nameof(WidgetSwap), _english.WidgetSwap);

    public string WidgetNext => Text.Get(nameof(WidgetNext), _english.WidgetNext);

    public string JumpListCompactWindow => Text.Get(nameof(JumpListCompactWindow), _english.JumpListCompactWindow);

    public string JumpListQuickConvert => Text.Get(nameof(JumpListQuickConvert), _english.JumpListQuickConvert);

    public string JumpListConvertClipboard => Text.Get(nameof(JumpListConvertClipboard), _english.JumpListConvertClipboard);

    public string QuickConvert => Text.Get(nameof(QuickConvert), _english.QuickConvert);

    public string TrayOfflineRatesFrom(string date) =>
        Text.Format(nameof(TrayOfflineRatesFrom), () => _english.TrayOfflineRatesFrom(date), date);

    public string BackupHeader => Text.Get(nameof(BackupHeader), _english.BackupHeader);

    public string ExportSettings => Text.Get(nameof(ExportSettings), _english.ExportSettings);

    public string ImportSettings => Text.Get(nameof(ImportSettings), _english.ImportSettings);

    public string SettingsImported => Text.Get(nameof(SettingsImported), _english.SettingsImported);

    public string BackupImportFailed => Text.Get(nameof(BackupImportFailed), _english.BackupImportFailed);

    public string BackupImportPartial => Text.Get(nameof(BackupImportPartial), _english.BackupImportPartial);

    public string BackupExportFailed => Text.Get(nameof(BackupExportFailed), _english.BackupExportFailed);

    public string LanguageSystemDefault => Text.Get(nameof(LanguageSystemDefault), _english.LanguageSystemDefault);

    public string LanguageRestartRequired => Text.Get(nameof(LanguageRestartRequired), _english.LanguageRestartRequired);

    public string StartWithWindows => Text.Get(nameof(StartWithWindows), _english.StartWithWindows);

    public string StartupDisabledByUser => Text.Get(nameof(StartupDisabledByUser), _english.StartupDisabledByUser);

    public string StartupManagedByPolicy => Text.Get(nameof(StartupManagedByPolicy), _english.StartupManagedByPolicy);

    public string OpenWindowsSettings => Text.Get(nameof(OpenWindowsSettings), _english.OpenWindowsSettings);

    public string StartupStayInTrayHint => Text.Get(nameof(StartupStayInTrayHint), _english.StartupStayInTrayHint);
}
