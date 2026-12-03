using xRate.Presentation.Abstractions;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>Phase 11 (T32) : « Start with Windows » dans les réglages, états du tableau PHASE11.md §3.5.</summary>
public class SettingsViewModelStartupTests
{
    private readonly StubPreferences _preferences = new();
    private readonly FakeStartupRegistration _startup = new();

    private SettingsViewModel Create(IStartupRegistration? startup) =>
        new(_preferences, _preferences.UpdateAsync, new ImmediateDispatcher(), EnglishAppTexts.Instance,
            hotkeys: null, clipboardHotkeys: null, startup);

    private SettingsViewModel Create() => Create(_startup);

    [Fact]
    public void WithoutRegistration_SettingIsHidden()
    {
        using var vm = Create(null);

        Assert.Equal(StartupState.Unavailable, vm.StartupState);
        Assert.False(vm.IsStartupAvailable);
        Assert.False(vm.StartWithWindows);
        Assert.False(vm.HasStartupStatus);
    }

    [Fact]
    public void OlderConstructors_HideTheSetting()
    {
        using var vm = new SettingsViewModel(_preferences, _preferences.UpdateAsync, new ImmediateDispatcher());

        Assert.False(vm.IsStartupAvailable);
    }

    [Fact]
    public void UnavailableState_SettingIsHidden()
    {
        _startup.State = StartupState.Unavailable;

        using var vm = Create();

        Assert.False(vm.IsStartupAvailable);
    }

    [Fact]
    public void Disabled_OffAndEditable_NoText()
    {
        using var vm = Create();

        Assert.True(vm.IsStartupAvailable);
        Assert.False(vm.StartWithWindows);
        Assert.True(vm.IsStartupToggleEnabled);
        Assert.False(vm.HasStartupStatus);
        Assert.False(vm.ShowStartupSettingsLink);
    }

    [Fact]
    public void Enabled_OnAndEditable()
    {
        _startup.State = StartupState.Enabled;
        _preferences.Current.StayInTray = true;

        using var vm = Create();

        Assert.True(vm.StartWithWindows);
        Assert.True(vm.IsStartupToggleEnabled);
        Assert.False(vm.HasStartupStatus);
    }

    [Fact]
    public void DisabledByUser_OffLocked_TextAndLink()
    {
        _startup.State = StartupState.DisabledByUser;

        using var vm = Create();

        Assert.False(vm.StartWithWindows);
        Assert.False(vm.IsStartupToggleEnabled);
        Assert.Equal(EnglishAppTexts.Instance.StartupDisabledByUser, vm.StartupStatusText);
        Assert.True(vm.ShowStartupSettingsLink);
    }

    [Theory]
    [InlineData(StartupState.DisabledByPolicy, false)]
    [InlineData(StartupState.EnabledByPolicy, true)]
    public void Policy_Locked_ManagedText(StartupState state, bool on)
    {
        _startup.State = state;

        using var vm = Create();

        Assert.Equal(on, vm.StartWithWindows);
        Assert.False(vm.IsStartupToggleEnabled);
        Assert.Equal(EnglishAppTexts.Instance.StartupManagedByPolicy, vm.StartupStatusText);
        Assert.False(vm.ShowStartupSettingsLink);
    }

    [Fact]
    public async Task TurnOn_Accepted_StaysOn()
    {
        _preferences.Current.StayInTray = true;
        using var vm = Create();

        vm.StartWithWindows = true;
        await vm.LastStartupOperation;

        Assert.Equal(1, _startup.EnableCount);
        Assert.Equal(StartupState.Enabled, vm.StartupState);
        Assert.True(vm.StartWithWindows);
        Assert.Equal(0, _preferences.UpdateCount); // nothing in preferences.json
    }

    [Fact]
    public async Task TurnOn_Refused_SwitchGoesBack()
    {
        _startup.EnableResult = StartupState.Disabled;
        using var vm = Create();

        vm.StartWithWindows = true;
        await vm.LastStartupOperation;

        Assert.Equal(1, _startup.EnableCount);
        Assert.False(vm.StartWithWindows);
        Assert.Equal(StartupState.Disabled, vm.StartupState);
    }

    [Fact]
    public async Task TurnOn_LockedMeanwhile_SwitchGoesBackLocked()
    {
        using var vm = Create();
        _startup.State = StartupState.DisabledByUser; // changed in Windows settings since the last read

        vm.StartWithWindows = true;
        await vm.LastStartupOperation;

        Assert.False(vm.StartWithWindows);
        Assert.False(vm.IsStartupToggleEnabled);
        Assert.True(vm.ShowStartupSettingsLink);
    }

    [Fact]
    public async Task TurnOff_DisablesTheTask()
    {
        _startup.State = StartupState.Enabled;
        using var vm = Create();

        vm.StartWithWindows = false;
        await vm.LastStartupOperation;

        Assert.Equal(1, _startup.DisableCount);
        Assert.Equal(StartupState.Disabled, vm.StartupState);
        Assert.False(vm.StartWithWindows);
    }

    [Fact]
    public async Task TurnOff_UsesTheStateReturnedByDisable_WithoutASeparateRead()
    {
        _startup.State = StartupState.Enabled;
        using var vm = Create();
        int reads = _startup.GetCount;

        vm.StartWithWindows = false;
        await vm.LastStartupOperation;

        Assert.Equal(reads, _startup.GetCount);
        Assert.Equal(StartupState.Disabled, vm.StartupState);
    }

    [Fact]
    public async Task TurnOff_LockedMeanwhile_ShowsTheFreshLockedState()
    {
        _startup.State = StartupState.Enabled;
        using var vm = Create();
        _startup.State = StartupState.EnabledByPolicy; // changed by a policy since the last read

        vm.StartWithWindows = false;
        await vm.LastStartupOperation;

        Assert.True(vm.StartWithWindows);
        Assert.False(vm.IsStartupToggleEnabled);
        Assert.Equal(StartupState.EnabledByPolicy, vm.StartupState);
    }

    [Fact]
    public async Task Refresh_ReadsTheSystemStateAgain_WithoutCallingWindowsToChangeIt()
    {
        using var vm = Create();
        _startup.State = StartupState.DisabledByUser;

        await vm.RefreshStartupAsync();

        Assert.Equal(StartupState.DisabledByUser, vm.StartupState);
        Assert.Equal(2, _startup.GetCount);
        Assert.Equal(0, _startup.EnableCount);
        Assert.Equal(0, _startup.DisableCount);
    }

    [Fact]
    public async Task Refresh_AfterTurnedOnInWindows_SwitchFollowsWithoutRequest()
    {
        using var vm = Create();
        _startup.State = StartupState.Enabled;

        await vm.RefreshStartupAsync();

        Assert.True(vm.StartWithWindows);
        Assert.Equal(0, _startup.EnableCount);
    }

    [Fact]
    public async Task EnabledWithoutKeepInTray_ShowsHint_WithoutChangingPreferences()
    {
        _preferences.Current.StayInTray = false;
        using var vm = Create();

        vm.StartWithWindows = true;
        await vm.LastStartupOperation;

        Assert.Equal(EnglishAppTexts.Instance.StartupStayInTrayHint, vm.StartupStatusText);
        Assert.False(_preferences.Current.StayInTray);
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public void Hint_FollowsKeepInTray()
    {
        _startup.State = StartupState.Enabled;
        _preferences.Current.StayInTray = false;
        using var vm = Create();
        Assert.True(vm.HasStartupStatus);

        vm.StayInTray = true;
        Assert.False(vm.HasStartupStatus);

        _preferences.ChangeExternally(p => p.StayInTray = false);
        Assert.Equal(EnglishAppTexts.Instance.StartupStayInTrayHint, vm.StartupStatusText);
    }

    [Fact]
    public void Hint_NotShownWhenOff()
    {
        _preferences.Current.StayInTray = false;

        using var vm = Create();

        Assert.False(vm.HasStartupStatus);
    }

    [Fact]
    public async Task StaleAnswer_IsIgnored_LatestWins()
    {
        var gate = new TaskCompletionSource();
        _startup.State = StartupState.Enabled;
        using var vm = Create();
        _startup.Gate = gate.Task;

        var slowRefresh = vm.RefreshStartupAsync(); // pending
        _startup.Gate = null;
        vm.StartWithWindows = false;               // latest: completes now
        await vm.LastStartupOperation;
        gate.SetResult();
        await slowRefresh;

        Assert.False(vm.StartWithWindows);
        Assert.Equal(StartupState.Disabled, vm.StartupState);
    }

    [Fact]
    public async Task AfterDispose_AnswersAreIgnored()
    {
        var gate = new TaskCompletionSource();
        var vm = Create();
        _startup.Gate = gate.Task;
        _startup.State = StartupState.DisabledByUser;
        var refresh = vm.RefreshStartupAsync();

        vm.Dispose();
        gate.SetResult();
        await refresh;

        Assert.Equal(StartupState.Disabled, vm.StartupState);
    }

    [Fact]
    public void Labels_ComeFromTheTexts()
    {
        using var vm = Create();

        Assert.Equal(EnglishAppTexts.Instance.StartWithWindows, vm.StartWithWindowsLabel);
        Assert.Equal(EnglishAppTexts.Instance.OpenWindowsSettings, vm.OpenWindowsSettingsLabel);
    }
}
