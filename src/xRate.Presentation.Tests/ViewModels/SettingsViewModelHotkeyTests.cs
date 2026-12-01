using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Hotkeys;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>Réglages du raccourci avec <see cref="HotkeyController"/> : texte, état, conflit.</summary>
public class SettingsViewModelHotkeyTests
{
    private const HotkeyModifiers WinShift = HotkeyModifiers.Win | HotkeyModifiers.Shift;

    private readonly StubPreferences _preferences = new();
    private readonly FakeGlobalHotkey _hotkey = new();

    private (SettingsViewModel Vm, HotkeyController Hotkeys) Create(bool start = true)
    {
        var dispatcher = new ImmediateDispatcher();
        var hotkeys = new HotkeyController(_hotkey, _preferences, dispatcher);
        if (start) hotkeys.Start();
        var vm = new SettingsViewModel(_preferences, _preferences.UpdateAsync, dispatcher, EnglishAppTexts.Instance, hotkeys);
        return (vm, hotkeys);
    }

    [Fact]
    public void LegacyCtor_TextWithoutStatus()
    {
        using var vm = new SettingsViewModel(_preferences, _preferences.UpdateAsync, new ImmediateDispatcher());

        Assert.Equal("Ctrl + Alt + X", vm.HotkeyText);
        Assert.Equal(string.Empty, vm.HotkeyStatusText);
        Assert.Null(vm.HotkeyStatus);
    }

    [Fact]
    public void Registered_ShowsActive()
    {
        var (vm, hotkeys) = Create();
        using (vm)
        using (hotkeys)
        {
            Assert.Equal("Ctrl + Alt + X", vm.HotkeyText);
            Assert.Equal("Shortcut active", vm.HotkeyStatusText);
            Assert.False(vm.HasHotkeyProblem);
        }
    }

    [Fact]
    public void NotStarted_EmptyStatus()
    {
        var (vm, hotkeys) = Create(start: false);
        using (vm)
        using (hotkeys)
        {
            Assert.Equal(string.Empty, vm.HotkeyStatusText);
        }
    }

    [Fact]
    public async Task TrySet_Free_RegistersAndWritesOnce()
    {
        var (vm, hotkeys) = Create();
        using (vm)
        using (hotkeys)
        {
            Assert.True(vm.TrySetHotkey(WinShift, 'C'));
            await vm.LastWrite;

            Assert.Equal("Win + Shift + C", vm.HotkeyText);
            Assert.Equal((WinShift, (int)'C'), _hotkey.Registered[HotkeyController.HotkeyId]);
            Assert.Equal(WinShift, _preferences.Current.Compact.HotkeyModifiers);
            Assert.Equal('C', _preferences.Current.Compact.HotkeyKey);
            Assert.Equal(1, _preferences.UpdateCount);
        }
    }

    [Fact]
    public void TrySet_Conflict_RejectedOldKept_ConflictShown()
    {
        var (vm, hotkeys) = Create();
        using (vm)
        using (hotkeys)
        {
            _hotkey.Taken.Add((WinShift, 'C'));

            Assert.False(vm.TrySetHotkey(WinShift, 'C'));

            Assert.Equal("Ctrl + Alt + X", vm.HotkeyText);
            Assert.Equal("Shortcut in use by another app", vm.HotkeyStatusText);
            Assert.True(vm.HasHotkeyProblem);
            Assert.Equal(0, _preferences.UpdateCount);
            Assert.True(_hotkey.Registered.ContainsKey(HotkeyController.HotkeyId));
        }
    }

    [Fact]
    public async Task Disable_UnregistersImmediately_ShowsOff()
    {
        var (vm, hotkeys) = Create();
        using (vm)
        using (hotkeys)
        {
            vm.HotkeyEnabled = false;
            await vm.LastWrite;

            Assert.Empty(_hotkey.Registered);
            Assert.Equal("Off", vm.HotkeyStatusText);
            Assert.False(_preferences.Current.Compact.HotkeyEnabled);

            vm.HotkeyEnabled = true;
            Assert.Equal("Shortcut active", vm.HotkeyStatusText);
        }
    }

    [Fact]
    public async Task Reset_GoesThroughController()
    {
        _preferences.Current.Compact.HotkeyModifiers = WinShift;
        _preferences.Current.Compact.HotkeyKey = 'C';
        var (vm, hotkeys) = Create();
        using (vm)
        using (hotkeys)
        {
            vm.ResetHotkeyCommand.Execute(null);
            await vm.LastWrite;

            Assert.True(vm.IsDefaultHotkey);
            Assert.Equal((HotkeyModifiers.Control | HotkeyModifiers.Alt, (int)'X'), _hotkey.Registered[HotkeyController.HotkeyId]);
        }
    }

    [Fact]
    public void Failed_ShowsFailedText()
    {
        _hotkey.ForcedResult = HotkeyRegistration.Failed;
        var (vm, hotkeys) = Create();
        using (vm)
        using (hotkeys)
        {
            Assert.Equal("Couldn't register shortcut", vm.HotkeyStatusText);
        }
    }

    [Fact]
    public void TrySet_SameShortcutAfterStartupConflict_RetriesWithoutWriting()
    {
        const HotkeyModifiers CtrlAlt = HotkeyModifiers.Control | HotkeyModifiers.Alt;
        _hotkey.Taken.Add((CtrlAlt, 'X'));
        var (vm, hotkeys) = Create();
        using (vm)
        using (hotkeys)
        {
            Assert.False(hotkeys.IsActive);
            _hotkey.Taken.Clear(); // l'autre application a libéré le raccourci

            Assert.True(vm.TrySetHotkey(CtrlAlt, 'X'));

            Assert.True(hotkeys.IsActive);
            Assert.Equal((CtrlAlt, (int)'X'), _hotkey.Registered[HotkeyController.HotkeyId]);
            Assert.Equal(0, _preferences.UpdateCount);
        }
    }

    [Fact]
    public async Task TrySet_WriteFailure_ControllerBackToPreferences()
    {
        var (vm, hotkeys) = Create();
        using (vm)
        using (hotkeys)
        {
            _preferences.UpdateFailure = new IOException("disk full");

            Assert.True(vm.TrySetHotkey(WinShift, 'C'));
            await vm.LastWrite;

            Assert.Equal((HotkeyModifiers.Control | HotkeyModifiers.Alt, (int)'X'), _hotkey.Registered[HotkeyController.HotkeyId]);
            Assert.Equal("Ctrl + Alt + X", vm.HotkeyText);
        }
    }

    [Fact]
    public void Recording_SuspendsThenRestores_TextAndPreferencesUnchanged()
    {
        var (vm, hotkeys) = Create();
        using (vm)
        using (hotkeys)
        {
            vm.SetHotkeyRecording(true);
            Assert.Empty(_hotkey.Registered);
            Assert.Equal("Shortcut active", vm.HotkeyStatusText);
            Assert.True(vm.HotkeyEnabled);

            vm.SetHotkeyRecording(false);
            Assert.True(_hotkey.Registered.ContainsKey(HotkeyController.HotkeyId));
            Assert.Equal(0, _preferences.UpdateCount);
        }
    }
}
