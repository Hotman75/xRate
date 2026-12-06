using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Hotkeys;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>"Quick convert shortcut" section of the settings, linked with compact and clipboard shortcuts.</summary>
public sealed class SettingsViewModelQuickConvertTests : IDisposable
{
    private const HotkeyModifiers CtrlAlt = HotkeyModifiers.Control | HotkeyModifiers.Alt;

    private readonly StubPreferences _preferences = new();
    private readonly FakeGlobalHotkey _hotkey = new();
    private readonly ImmediateDispatcher _dispatcher = new();
    private readonly HotkeyController _compact;
    private readonly HotkeyController _clipboard;
    private readonly HotkeyController _quickConvert;

    public SettingsViewModelQuickConvertTests()
    {
        _compact = new HotkeyController(_hotkey, _preferences, _dispatcher, HotkeySlot.Compact);
        _clipboard = new HotkeyController(_hotkey, _preferences, _dispatcher, HotkeySlot.Clipboard);
        _quickConvert = new HotkeyController(_hotkey, _preferences, _dispatcher, HotkeySlot.QuickConvert);
        HotkeyController.Link(_compact, _clipboard, _quickConvert);
        _compact.Start();
        _clipboard.Start();
        _quickConvert.Start();
    }

    public void Dispose()
    {
        _compact.Dispose();
        _clipboard.Dispose();
        _quickConvert.Dispose();
    }

    private SettingsViewModel Create() =>
        new(_preferences, _preferences.UpdateAsync, _dispatcher, EnglishAppTexts.Instance, _compact, _clipboard, _quickConvert, startup: null);

    [Fact]
    public void Defaults_OffWithCtrlAltK()
    {
        using var vm = Create();

        Assert.False(vm.QuickConvertHotkeyEnabled);
        Assert.Equal("Ctrl + Alt + K", vm.QuickConvertHotkeyText);
        Assert.Equal("Off", vm.QuickConvertHotkeyStatusText);
        Assert.True(vm.IsDefaultQuickConvertHotkey);
        Assert.False(vm.HasQuickConvertHotkeyProblem);
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public void Enable_RegistersId3AndWrites()
    {
        using var vm = Create();

        vm.QuickConvertHotkeyEnabled = true;

        Assert.True(_preferences.Current.QuickConvertHotkey.Enabled);
        Assert.True(_quickConvert.IsActive);
        Assert.Equal((CtrlAlt, (int)'K'), _hotkey.Registered[3]);
        Assert.Equal("Shortcut active", vm.QuickConvertHotkeyStatusText);
    }

    [Fact]
    public void TrySetQuickConvertHotkey_WritesTheNewShortcut_AndResetRestoresIt()
    {
        using var vm = Create();
        vm.QuickConvertHotkeyEnabled = true;

        Assert.True(vm.TrySetQuickConvertHotkey(CtrlAlt | HotkeyModifiers.Shift, 'Q'));
        Assert.Equal('Q', _preferences.Current.QuickConvertHotkey.Key);
        Assert.Equal("Ctrl + Alt + Shift + Q", vm.QuickConvertHotkeyText);
        Assert.False(vm.IsDefaultQuickConvertHotkey);

        vm.ResetQuickConvertHotkeyCommand.Execute(null);
        Assert.Equal('K', _preferences.Current.QuickConvertHotkey.Key);
        Assert.True(vm.IsDefaultQuickConvertHotkey);
    }

    [Theory]
    [InlineData('X')] // Compact
    [InlineData('C')] // Clipboard
    public void SiblingShortcut_IsRefusedWithSiblingConflictText(int siblingKey)
    {
        using var vm = Create();
        vm.QuickConvertHotkeyEnabled = true;

        Assert.False(vm.TrySetQuickConvertHotkey(CtrlAlt, siblingKey));

        Assert.Equal('K', _preferences.Current.QuickConvertHotkey.Key);
        Assert.True(vm.HasQuickConvertHotkeyProblem);
        Assert.Equal("Same shortcut as another xRate shortcut", vm.QuickConvertHotkeyStatusText);
    }

    [Fact]
    public void SameCombinationAsClipboardInPreferences_ShowsSiblingConflict()
    {
        using var vm = Create();

        _preferences.ChangeExternally(p =>
        {
            p.ClipboardHotkey.Enabled = true;
            p.QuickConvertHotkey.Enabled = true;
            p.QuickConvertHotkey.Key = 'C';
        });

        Assert.Equal(HotkeyRegistration.Conflict, vm.QuickConvertHotkeyStatus);
        Assert.Equal("Same shortcut as another xRate shortcut", vm.QuickConvertHotkeyStatusText);
        Assert.True(vm.HasQuickConvertHotkeyProblem);
    }

    [Fact]
    public void ExternalChange_IsReadBackWithoutWriting()
    {
        using var vm = Create();

        _preferences.ChangeExternally(p =>
        {
            p.QuickConvertHotkey.Enabled = true;
            p.QuickConvertHotkey.Key = 'J';
        });

        Assert.True(vm.QuickConvertHotkeyEnabled);
        Assert.Equal("Ctrl + Alt + J", vm.QuickConvertHotkeyText);
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public void Recording_SuspendsAndResumesTheQuickConvertShortcut()
    {
        using var vm = Create();
        vm.QuickConvertHotkeyEnabled = true;

        vm.SetQuickConvertHotkeyRecording(true);
        Assert.True(_quickConvert.IsSuspended);

        vm.SetQuickConvertHotkeyRecording(false);
        Assert.False(_quickConvert.IsSuspended);
        Assert.True(_quickConvert.IsActive);
    }

    [Fact]
    public async Task WriteFailure_RevertsAndResyncsController()
    {
        using var vm = Create();
        vm.QuickConvertHotkeyEnabled = true;
        await vm.LastWrite;
        _preferences.UpdateFailure = new IOException("disk full");

        Assert.True(vm.TrySetQuickConvertHotkey(CtrlAlt, 'Q'));
        await vm.LastWrite;

        Assert.Equal("Ctrl + Alt + K", vm.QuickConvertHotkeyText);
        Assert.Equal((CtrlAlt, (int)'K'), _hotkey.Registered[3]);
    }

    [Fact]
    public void LegacyConstructors_StillInitializeQuickConvertText()
    {
        using var vm = new SettingsViewModel(_preferences, _preferences.UpdateAsync, _dispatcher, EnglishAppTexts.Instance, _compact, _clipboard);

        Assert.Equal("Ctrl + Alt + K", vm.QuickConvertHotkeyText);
        Assert.Equal("Off", vm.QuickConvertHotkeyStatusText);
    }
}
