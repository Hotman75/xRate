using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Hotkeys;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>Phase 7b : section « Convert clipboard shortcut » et « Keep conversion history » des réglages.</summary>
public sealed class SettingsViewModelClipboardTests : IDisposable
{
    private const HotkeyModifiers CtrlAlt = HotkeyModifiers.Control | HotkeyModifiers.Alt;

    private readonly StubPreferences _preferences = new();
    private readonly FakeGlobalHotkey _hotkey = new();
    private readonly ImmediateDispatcher _dispatcher = new();
    private readonly HotkeyController _compact;
    private readonly HotkeyController _clipboard;

    public SettingsViewModelClipboardTests()
    {
        _compact = new HotkeyController(_hotkey, _preferences, _dispatcher, HotkeySlot.Compact);
        _clipboard = new HotkeyController(_hotkey, _preferences, _dispatcher, HotkeySlot.Clipboard);
        HotkeyController.Link(_compact, _clipboard);
        _compact.Start();
        _clipboard.Start();
    }

    public void Dispose()
    {
        _compact.Dispose();
        _clipboard.Dispose();
    }

    private SettingsViewModel Create() =>
        new(_preferences, _preferences.UpdateAsync, _dispatcher, EnglishAppTexts.Instance, _compact, _clipboard);

    [Fact]
    public void Defaults_OffWithCtrlAltC()
    {
        using var vm = Create();

        Assert.False(vm.ClipboardHotkeyEnabled);
        Assert.Equal("Ctrl + Alt + C", vm.ClipboardHotkeyText);
        Assert.Equal("Off", vm.ClipboardHotkeyStatusText);
        Assert.True(vm.IsDefaultClipboardHotkey);
        Assert.False(vm.ClipboardCopyResult);
        Assert.False(vm.ClipboardUseSelection);
        Assert.True(vm.KeepConversionHistory);
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public void SameCombinationAsCompact_ShowsAnExplicitSiblingConflict()
    {
        using var vm = Create();

        _preferences.ChangeExternally(p =>
        {
            p.ClipboardHotkey.Enabled = true;
            p.ClipboardHotkey.Key = 'X';
        });

        Assert.Equal(HotkeyRegistration.Conflict, vm.ClipboardHotkeyStatus);
        Assert.Equal("Same shortcut as the other xRate shortcut", vm.ClipboardHotkeyStatusText);
        Assert.True(vm.HasClipboardHotkeyProblem);
    }

    [Fact]
    public void LegacyConstructors_StillWork()
    {
        using var vm = new SettingsViewModel(_preferences, _preferences.UpdateAsync, _dispatcher, EnglishAppTexts.Instance, _compact);

        Assert.Equal("Ctrl + Alt + C", vm.ClipboardHotkeyText);
        Assert.Equal("Ctrl + Alt + X", vm.HotkeyText);
    }

    [Fact]
    public void Enable_RegistersAndWrites()
    {
        using var vm = Create();

        vm.ClipboardHotkeyEnabled = true;

        Assert.True(_preferences.Current.ClipboardHotkey.Enabled);
        Assert.True(_clipboard.IsActive);
        Assert.Equal("Shortcut active", vm.ClipboardHotkeyStatusText);
    }

    [Fact]
    public void Options_AreWritten()
    {
        using var vm = Create();

        vm.ClipboardCopyResult = true;
        vm.ClipboardUseSelection = true;
        vm.KeepConversionHistory = false;

        Assert.True(_preferences.Current.ClipboardHotkey.CopyResult);
        Assert.True(_preferences.Current.ClipboardHotkey.UseSelection);
        Assert.False(_preferences.Current.KeepConversionHistory);
    }

    [Fact]
    public void TrySetClipboardHotkey_WritesTheNewShortcut_AndResetRestoresIt()
    {
        using var vm = Create();
        vm.ClipboardHotkeyEnabled = true;

        Assert.True(vm.TrySetClipboardHotkey(CtrlAlt | HotkeyModifiers.Shift, 'V'));
        Assert.Equal('V', _preferences.Current.ClipboardHotkey.Key);
        Assert.Equal("Ctrl + Alt + Shift + V", vm.ClipboardHotkeyText);
        Assert.False(vm.IsDefaultClipboardHotkey);

        vm.ResetClipboardHotkeyCommand.Execute(null);
        Assert.Equal('C', _preferences.Current.ClipboardHotkey.Key);
        Assert.True(vm.IsDefaultClipboardHotkey);
    }

    [Fact]
    public void CompactShortcut_IsRefused()
    {
        using var vm = Create();
        vm.ClipboardHotkeyEnabled = true;

        Assert.False(vm.TrySetClipboardHotkey(CtrlAlt, 'X'));

        Assert.Equal('C', _preferences.Current.ClipboardHotkey.Key);
        Assert.True(vm.HasClipboardHotkeyProblem);
    }

    [Fact]
    public void ExternalChange_IsReadBack()
    {
        using var vm = Create();

        _preferences.ChangeExternally(p =>
        {
            p.ClipboardHotkey.Enabled = true;
            p.ClipboardHotkey.CopyResult = true;
            p.KeepConversionHistory = false;
        });

        Assert.True(vm.ClipboardHotkeyEnabled);
        Assert.True(vm.ClipboardCopyResult);
        Assert.False(vm.KeepConversionHistory);
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public void Recording_SuspendsTheClipboardShortcut()
    {
        using var vm = Create();
        vm.ClipboardHotkeyEnabled = true;

        vm.SetClipboardHotkeyRecording(true);
        Assert.True(_clipboard.IsSuspended);

        vm.SetClipboardHotkeyRecording(false);
        Assert.False(_clipboard.IsSuspended);
        Assert.True(_clipboard.IsActive);
    }
}
