using CommunityToolkit.Mvvm.ComponentModel;
using xRate.Core.Settings;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Trend part of the settings: "Trend period" of the favorites' sparkline and change percentage (1 week, 1 month,
/// 3 months, 1 year). App only: the Command Palette extension keeps one week.
/// </summary>
public sealed partial class SettingsViewModel
{
    /// <summary>Period of the favorites' sparkline and change percentage (1 week by default).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TrendPeriodIndex))]
    public partial TrendPeriod TrendPeriod { get; set; }

    /// <summary>
    /// Index of <see cref="TrendPeriod"/> in the settings list (0 1 week, 1 1 month, 2 3 months, 3 1 year), for a
    /// ComboBox with static items (no .NET object handed to XAML). An out-of-range index is ignored.
    /// </summary>
    public int TrendPeriodIndex
    {
        get => (int)TrendPeriod;
        set
        {
            var period = (TrendPeriod)value;
            if (Enum.IsDefined(period)) TrendPeriod = period;
        }
    }

    partial void OnTrendPeriodChanged(TrendPeriod value) => WriteIfUser(p => p.TrendPeriod = value);

    /// <summary>Copies the trend section (called by <c>LoadFrom</c>, writes suspended).</summary>
    private void LoadTrendFrom(AppPreferences p) => TrendPeriod = p.TrendPeriod.OrDefault();
}
