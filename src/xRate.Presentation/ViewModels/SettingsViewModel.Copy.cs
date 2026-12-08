using CommunityToolkit.Mvvm.ComponentModel;
using xRate.Core.Settings;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Copy part of the settings: "Decimal separator in copies" (Automatic, Period, Comma). Applies to the formatted copies
/// of the app and of the Command Palette extension, never to the display.
/// </summary>
public sealed partial class SettingsViewModel
{
    /// <summary>Decimal separator of the formatted copies (Automatic by default).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CopyDecimalSeparatorIndex))]
    public partial CopyDecimalSeparator CopyDecimalSeparator { get; set; }

    /// <summary>
    /// Index of <see cref="CopyDecimalSeparator"/> in the settings list (0 Automatic, 1 Period, 2 Comma), for a
    /// ComboBox with static items (no .NET object handed to XAML). An out-of-range index is ignored.
    /// </summary>
    public int CopyDecimalSeparatorIndex
    {
        get => (int)CopyDecimalSeparator;
        set
        {
            var separator = (CopyDecimalSeparator)value;
            if (Enum.IsDefined(separator)) CopyDecimalSeparator = separator;
        }
    }

    partial void OnCopyDecimalSeparatorChanged(CopyDecimalSeparator value) => WriteIfUser(p => p.CopyDecimalSeparator = value);

    /// <summary>Copies the copy section (called by <c>LoadFrom</c>, writes suspended).</summary>
    private void LoadCopyFrom(AppPreferences p) =>
        CopyDecimalSeparator = Enum.IsDefined(p.CopyDecimalSeparator) ? p.CopyDecimalSeparator : CopyDecimalSeparator.Automatic;
}
