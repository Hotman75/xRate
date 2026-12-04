using xRate.Core.Settings;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.ViewModels;

public class SettingsViewModelTests
{
    private readonly StubPreferences _preferences = new();

    private SettingsViewModel Create() => new(_preferences, _preferences.UpdateAsync, new ImmediateDispatcher());

    [Fact]
    public void Ctor_ReadsPreferencesWithoutWriting()
    {
        _preferences.Current.ShowSparklines = false;
        _preferences.Current.Theme = AppTheme.Dark;
        _preferences.Current.UseWindowsAccent = true;
        _preferences.Current.StayInTray = true;
        _preferences.Current.Compact.HotkeyModifiers = HotkeyModifiers.Win | HotkeyModifiers.Shift;
        _preferences.Current.Compact.HotkeyKey = 'C';

        using var vm = Create();

        Assert.False(vm.ShowSparklines);
        Assert.True(vm.ShowHistoryChart);
        Assert.Equal(AppTheme.Dark, vm.Theme);
        Assert.True(vm.UseWindowsAccent);
        Assert.True(vm.StayInTray);
        Assert.True(vm.HotkeyEnabled);
        Assert.Equal(HotkeyModifiers.Win | HotkeyModifiers.Shift, vm.HotkeyModifiers);
        Assert.Equal('C', vm.HotkeyKey);
        Assert.False(vm.IsDefaultHotkey);
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public async Task Toggles_WriteEachPreference()
    {
        using var vm = Create();

        vm.ShowSparklines = false;
        vm.ShowHistoryChart = false;
        vm.Theme = AppTheme.Light;
        vm.UseWindowsAccent = true;
        vm.StayInTray = true;
        vm.HotkeyEnabled = false;
        await vm.LastWrite;

        var p = _preferences.Current;
        Assert.False(p.ShowSparklines);
        Assert.False(p.ShowHistoryChart);
        Assert.Equal(AppTheme.Light, p.Theme);
        Assert.True(p.UseWindowsAccent);
        Assert.True(p.StayInTray);
        Assert.False(p.Compact.HotkeyEnabled);
        Assert.Equal(6, _preferences.UpdateCount);
    }

    [Fact]
    public void SameValue_NoWrite()
    {
        using var vm = Create();

        vm.ShowSparklines = true;
        vm.Theme = AppTheme.System;

        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public void ExternalChange_ReloadsWithoutWriting()
    {
        using var vm = Create();
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        _preferences.ChangeExternally(p =>
        {
            p.ShowHistoryChart = false;
            p.Theme = AppTheme.Dark;
        });

        Assert.False(vm.ShowHistoryChart);
        Assert.Equal(AppTheme.Dark, vm.Theme);
        Assert.Contains(nameof(SettingsViewModel.ShowHistoryChart), changed);
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public async Task WriteFails_RevertsToStoredValue()
    {
        using var vm = Create();
        _preferences.UpdateFailure = new IOException("locked");

        vm.StayInTray = true;
        await vm.LastWrite;

        Assert.False(vm.StayInTray);
        Assert.False(_preferences.Current.StayInTray);
    }

    [Fact]
    public async Task TrySetHotkey_Valid_WritesBothParts()
    {
        using var vm = Create();

        Assert.True(vm.TrySetHotkey(HotkeyModifiers.Control | HotkeyModifiers.Shift, 'K'));
        await vm.LastWrite;

        Assert.Equal(HotkeyModifiers.Control | HotkeyModifiers.Shift, vm.HotkeyModifiers);
        Assert.Equal('K', vm.HotkeyKey);
        Assert.Equal(HotkeyModifiers.Control | HotkeyModifiers.Shift, _preferences.Current.Compact.HotkeyModifiers);
        Assert.Equal('K', _preferences.Current.Compact.HotkeyKey);
        Assert.Equal(1, _preferences.UpdateCount);
        Assert.False(vm.IsDefaultHotkey);
    }

    [Theory]
    [InlineData(HotkeyModifiers.None, 'X')]
    [InlineData((HotkeyModifiers)0x10, 'X')]
    [InlineData(HotkeyModifiers.Control, 0x11)]
    [InlineData(HotkeyModifiers.Alt, 0xA0)]
    [InlineData(HotkeyModifiers.Alt, 0x5B)]
    [InlineData(HotkeyModifiers.Alt, 0)]
    [InlineData(HotkeyModifiers.Alt, 0xFF)]
    public void TrySetHotkey_Invalid_Rejected(HotkeyModifiers modifiers, int key)
    {
        using var vm = Create();

        Assert.False(vm.TrySetHotkey(modifiers, key));

        Assert.True(vm.IsDefaultHotkey);
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public async Task ResetHotkey_RestoresCtrlAltX()
    {
        _preferences.Current.Compact.HotkeyModifiers = HotkeyModifiers.Win;
        _preferences.Current.Compact.HotkeyKey = 'Q';
        using var vm = Create();

        vm.ResetHotkeyCommand.Execute(null);
        await vm.LastWrite;

        Assert.True(vm.IsDefaultHotkey);
        Assert.Equal(HotkeyModifiers.Control | HotkeyModifiers.Alt, _preferences.Current.Compact.HotkeyModifiers);
        Assert.Equal('X', _preferences.Current.Compact.HotkeyKey);
    }

    [Fact]
    public void InvalidStoredHotkey_ShowsDefault()
    {
        _preferences.Current.Compact.HotkeyModifiers = HotkeyModifiers.None;
        _preferences.Current.Compact.HotkeyKey = 0;

        using var vm = Create();

        Assert.True(vm.IsDefaultHotkey);
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public void Dispose_StopsFollowingPreferences()
    {
        var vm = Create();
        vm.Dispose();

        _preferences.ChangeExternally(p => p.ShowSparklines = false);

        Assert.True(vm.ShowSparklines);
    }
}
