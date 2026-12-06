using Microsoft.UI.Xaml;
using xRate.Presentation.Abstractions;
using xRate.Presentation.ViewModels;

namespace xRate.App.Views;

/// <summary>
/// Conversion tools sections of the settings panel: "Fees" and "Backup" (hidden while their ViewModel is null) and the texts
/// of the "Convert clipboard shortcut" and "Quick convert shortcut" sections (their ViewModel follows <see cref="ViewModel"/>).
/// </summary>
public sealed partial class SettingsPanel
{
    /// <summary>Interface texts of the shortcut sections (English by default).</summary>
    public IAppTexts Texts
    {
        get => ClipboardShortcutView.Texts;
        set
        {
            ClipboardShortcutView.Texts = value;
            QuickConvertShortcutView.Texts = value;
        }
    }

    /// <summary>Fees of the "Fees" section; null hides the section.</summary>
    public FeesViewModel? Fees
    {
        get => FeesSectionView.ViewModel;
        set
        {
            FeesSectionView.ViewModel = value;
            FeesSectionView.Visibility = value is null ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>Settings export / import of the "Backup" section; null hides the section.</summary>
    public BackupViewModel? Backup
    {
        get => BackupSectionView.ViewModel;
        set
        {
            BackupSectionView.ViewModel = value;
            BackupSectionView.Visibility = value is null ? Visibility.Collapsed : Visibility.Visible;
        }
    }
}
