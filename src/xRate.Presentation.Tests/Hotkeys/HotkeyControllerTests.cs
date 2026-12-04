using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Hotkeys;
using xRate.Presentation.Tests.Fakes;

namespace xRate.Presentation.Tests.Hotkeys;

public class HotkeyControllerTests
{
    private const HotkeyModifiers CtrlAlt = HotkeyModifiers.Control | HotkeyModifiers.Alt;
    private const HotkeyModifiers WinShift = HotkeyModifiers.Win | HotkeyModifiers.Shift;

    private readonly FakeGlobalHotkey _hotkey = new();
    private readonly StubPreferences _preferences = new();

    private HotkeyController Create(bool start = true)
    {
        var controller = new HotkeyController(_hotkey, _preferences, new ImmediateDispatcher());
        if (start) controller.Start();
        return controller;
    }

    [Fact]
    public void BeforeStart_NothingRegistered_StatusOff()
    {
        using var c = Create(start: false);

        Assert.Null(c.Status);
        Assert.Empty(_hotkey.Calls);
        Assert.Equal(CtrlAlt, c.Modifiers);
        Assert.Equal('X', c.Key);
    }

    [Fact]
    public void Start_RegistersPreferenceHotkey_WithFixedId()
    {
        _preferences.Current.Compact.HotkeyModifiers = WinShift;
        _preferences.Current.Compact.HotkeyKey = 'C';

        using var c = Create();

        Assert.Equal(HotkeyRegistration.Registered, c.Status);
        Assert.True(c.IsActive);
        Assert.Equal((WinShift, (int)'C'), _hotkey.Registered[HotkeyController.HotkeyId]);
    }

    [Fact]
    public void Start_Disabled_RegistersNothing()
    {
        _preferences.Current.Compact.HotkeyEnabled = false;

        using var c = Create();

        Assert.Null(c.Status);
        Assert.Empty(_hotkey.Calls);
    }

    [Fact]
    public void Start_Conflict_StatusConflict_NotActive()
    {
        _hotkey.Taken.Add((CtrlAlt, 'X'));

        using var c = Create();

        Assert.Equal(HotkeyRegistration.Conflict, c.Status);
        Assert.False(c.IsActive);
    }

    [Fact]
    public void Start_Failed_StatusFailed()
    {
        _hotkey.ForcedResult = HotkeyRegistration.Failed;

        using var c = Create();

        Assert.Equal(HotkeyRegistration.Failed, c.Status);
    }

    [Fact]
    public void TrySet_Free_Registers()
    {
        using var c = Create();

        Assert.True(c.TrySetHotkey(WinShift, 'C'));

        Assert.Equal((WinShift, (int)'C'), _hotkey.Registered[HotkeyController.HotkeyId]);
        Assert.Equal(WinShift, c.Modifiers);
        Assert.Equal(HotkeyRegistration.Registered, c.Status);
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public void TrySet_Conflict_RestoresPrevious()
    {
        using var c = Create();
        _hotkey.Taken.Add((WinShift, 'C'));

        Assert.False(c.TrySetHotkey(WinShift, 'C'));

        Assert.Equal(HotkeyRegistration.Conflict, c.Status);
        Assert.Equal(CtrlAlt, c.Modifiers);
        Assert.Equal('X', c.Key);
        Assert.True(c.IsActive);
        Assert.Equal((CtrlAlt, (int)'X'), _hotkey.Registered[HotkeyController.HotkeyId]);
    }

    [Fact]
    public void TrySet_Invalid_Rejected()
    {
        using var c = Create();
        _hotkey.Calls.Clear();

        Assert.False(c.TrySetHotkey(HotkeyModifiers.None, 'C'));
        Assert.False(c.TrySetHotkey(CtrlAlt, 0x11));

        Assert.Empty(_hotkey.Calls);
    }

    [Fact]
    public void TrySet_WhileDisabled_KeptWithoutRegistering()
    {
        _preferences.Current.Compact.HotkeyEnabled = false;
        using var c = Create();

        Assert.True(c.TrySetHotkey(WinShift, 'C'));

        Assert.Empty(_hotkey.Calls);
        Assert.Equal(WinShift, c.Modifiers);
        Assert.Null(c.Status);
    }

    [Fact]
    public void Disable_Unregisters_Enable_Registers()
    {
        using var c = Create();

        c.SetEnabled(false);
        Assert.Null(c.Status);
        Assert.False(c.IsActive);
        Assert.Empty(_hotkey.Registered);
        Assert.Contains($"Unregister:{HotkeyController.HotkeyId}", _hotkey.Calls);

        c.SetEnabled(true);
        Assert.Equal(HotkeyRegistration.Registered, c.Status);
        Assert.True(_hotkey.Registered.ContainsKey(HotkeyController.HotkeyId));
    }

    [Fact]
    public void ResetToDefault_RegistersCtrlAltX()
    {
        _preferences.Current.Compact.HotkeyModifiers = WinShift;
        _preferences.Current.Compact.HotkeyKey = 'C';
        using var c = Create();

        Assert.True(c.ResetToDefault());

        Assert.Equal((CtrlAlt, (int)'X'), _hotkey.Registered[HotkeyController.HotkeyId]);
    }

    [Fact]
    public void PreferencesChange_FollowsHotkeyAndEnabled()
    {
        using var c = Create();

        _preferences.ChangeExternally(p => p.Compact.HotkeyKey = 'Q');
        Assert.Equal((CtrlAlt, (int)'Q'), _hotkey.Registered[HotkeyController.HotkeyId]);

        _preferences.ChangeExternally(p => p.Compact.HotkeyEnabled = false);
        Assert.Empty(_hotkey.Registered);
        Assert.Null(c.Status);
    }

    [Fact]
    public void PreferencesChange_SameHotkey_NoReRegistration()
    {
        using var c = Create();
        _hotkey.Calls.Clear();

        _preferences.ChangeExternally(p => p.ShowSparklines = false);

        Assert.Empty(_hotkey.Calls);
    }

    [Fact]
    public void Pressed_RaisedForOwnIdOnly_WhenActive()
    {
        using var c = Create();
        int count = 0;
        c.Pressed += (_, _) => count++;

        _hotkey.Press(HotkeyController.HotkeyId);
        _hotkey.Press(42);
        Assert.Equal(1, count);

        c.SetEnabled(false);
        _hotkey.Press(HotkeyController.HotkeyId);
        Assert.Equal(1, count);
    }

    [Fact]
    public void Dispose_Unregisters()
    {
        var c = Create();

        c.Dispose();

        Assert.Empty(_hotkey.Registered);
        Assert.Null(c.Status);
    }

    [Fact]
    public void Suspend_ReleasesHotkey_KeepsStateAndPreferences_ResumeRestores()
    {
        using var c = Create();
        var fired = 0;
        c.Pressed += (_, _) => fired++;

        c.Suspend();

        Assert.Empty(_hotkey.Registered);
        Assert.True(c.IsSuspended);
        Assert.True(c.IsEnabled);
        Assert.Equal(HotkeyRegistration.Registered, c.Status);
        _hotkey.Press(HotkeyController.HotkeyId);
        Assert.Equal(0, fired);

        c.Resume();

        Assert.False(c.IsSuspended);
        Assert.Equal((CtrlAlt, (int)'X'), _hotkey.Registered[HotkeyController.HotkeyId]);
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public void TrySet_WhileSuspended_ChecksConflicts_RegistersOnResume()
    {
        using var c = Create();
        c.Suspend();
        _hotkey.Taken.Add((WinShift, 'T'));

        Assert.False(c.TrySetHotkey(WinShift, 'T'));
        Assert.Equal(HotkeyRegistration.Conflict, c.Status);
        Assert.Empty(_hotkey.Registered);

        Assert.True(c.TrySetHotkey(WinShift, 'C'));
        Assert.Empty(_hotkey.Registered);

        c.Resume();
        Assert.Equal((WinShift, (int)'C'), _hotkey.Registered[HotkeyController.HotkeyId]);
    }

    [Fact]
    public void Resync_FallsBackToPreferences()
    {
        using var c = Create();
        Assert.True(c.TrySetHotkey(WinShift, 'C')); // retained, preferences not written

        c.Resync();

        Assert.Equal((CtrlAlt, (int)'X'), _hotkey.Registered[HotkeyController.HotkeyId]);
        Assert.Equal(CtrlAlt, c.Modifiers);
    }
}
