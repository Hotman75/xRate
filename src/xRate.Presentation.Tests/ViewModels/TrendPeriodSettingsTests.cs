using xRate.Core.Settings;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>"Trend period" settings list: load, index (static ComboBox items) and write to preferences.json.</summary>
public class TrendPeriodSettingsTests
{
    private readonly StubPreferences _preferences = new();

    private SettingsViewModel CreateSettings() => new(_preferences, _preferences.UpdateAsync, new ImmediateDispatcher());

    [Fact]
    public void DefaultIsOneWeek_WithoutWriting()
    {
        using var vm = CreateSettings();

        Assert.Equal(TrendPeriod.Week, vm.TrendPeriod);
        Assert.Equal(0, vm.TrendPeriodIndex);
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public void LoadsTheStoredValue()
    {
        _preferences.Current.TrendPeriod = TrendPeriod.ThreeMonths;

        using var vm = CreateSettings();

        Assert.Equal(TrendPeriod.ThreeMonths, vm.TrendPeriod);
        Assert.Equal(2, vm.TrendPeriodIndex);
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public void UndefinedStoredValue_ShownAsOneWeek()
    {
        _preferences.Current.TrendPeriod = (TrendPeriod)9;

        using var vm = CreateSettings();

        Assert.Equal(TrendPeriod.Week, vm.TrendPeriod);
    }

    [Theory]
    [InlineData(1, TrendPeriod.Month)]
    [InlineData(2, TrendPeriod.ThreeMonths)]
    [InlineData(3, TrendPeriod.Year)]
    public void IndexChange_WritesThePreference(int index, TrendPeriod expected)
    {
        using var vm = CreateSettings();
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        vm.TrendPeriodIndex = index;

        Assert.Equal(expected, vm.TrendPeriod);
        Assert.Equal(expected, _preferences.Current.TrendPeriod);
        Assert.Equal(1, _preferences.UpdateCount);
        Assert.Contains(nameof(SettingsViewModel.TrendPeriodIndex), changed);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    public void OutOfRangeIndex_Ignored(int index)
    {
        _preferences.Current.TrendPeriod = TrendPeriod.Year;
        using var vm = CreateSettings();

        vm.TrendPeriodIndex = index;

        Assert.Equal(TrendPeriod.Year, vm.TrendPeriod);
        Assert.Equal(0, _preferences.UpdateCount);
    }
}
