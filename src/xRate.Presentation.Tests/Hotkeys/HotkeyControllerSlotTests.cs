using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Hotkeys;
using xRate.Presentation.Tests.Fakes;

namespace xRate.Presentation.Tests.Hotkeys;

/// <summary>Phase 7b : raccourci par emplacement (compact id 1, presse-papiers id 2) et conflit entre les deux.</summary>
public class HotkeyControllerSlotTests
{
    private const HotkeyModifiers CtrlAlt = HotkeyModifiers.Control | HotkeyModifiers.Alt;

    private readonly FakeGlobalHotkey _hotkey = new();
    private readonly StubPreferences _preferences = new();

    private HotkeyController Create(HotkeySlot slot)
    {
        var controller = new HotkeyController(_hotkey, _preferences, new ImmediateDispatcher(), slot);
        controller.Start();
        return controller;
    }

    [Fact]
    public void ClipboardSlot_OffByDefault_CtrlAltC()
    {
        using var c = Create(HotkeySlot.Clipboard);

        Assert.False(c.IsEnabled);
        Assert.Null(c.Status);
        Assert.Equal(CtrlAlt, c.Modifiers);
        Assert.Equal('C', c.Key);
        Assert.Equal('C', c.DefaultKey);
        Assert.Empty(_hotkey.Registered);
    }

    [Fact]
    public void ClipboardSlot_Enabled_RegistersWithId2_AndRaisesPressedForId2Only()
    {
        _preferences.Current.ClipboardHotkey.Enabled = true;
        using var c = Create(HotkeySlot.Clipboard);
        int pressed = 0;
        c.Pressed += (_, _) => pressed++;

        _hotkey.Press(1);
        _hotkey.Press(2);

        Assert.Equal(HotkeyRegistration.Registered, c.Status);
        Assert.Equal((CtrlAlt, (int)'C'), _hotkey.Registered[2]);
        Assert.Equal(1, pressed);
    }

    [Fact]
    public void ExistingConstructor_IsCompactSlot()
    {
        var c = new HotkeyController(_hotkey, _preferences, new ImmediateDispatcher());
        c.Start();

        Assert.Same(HotkeySlot.Compact, c.Slot);
        Assert.Equal((CtrlAlt, (int)'X'), _hotkey.Registered[1]);
        c.Dispose();
    }

    [Fact]
    public void ClipboardSlot_FollowsPreferences()
    {
        using var c = Create(HotkeySlot.Clipboard);

        _preferences.ChangeExternally(p =>
        {
            p.ClipboardHotkey.Enabled = true;
            p.ClipboardHotkey.Key = 'V';
        });

        Assert.True(c.IsEnabled);
        Assert.Equal((CtrlAlt, (int)'V'), _hotkey.Registered[2]);
    }

    [Fact]
    public void ResetToDefault_UsesSlotDefault()
    {
        _preferences.Current.ClipboardHotkey.Key = 'V';
        using var c = Create(HotkeySlot.Clipboard);

        Assert.True(c.ResetToDefault());

        Assert.Equal('C', c.Key);
    }

    [Fact]
    public void Linked_SameCombination_IsRefusedAsSiblingConflict()
    {
        _preferences.Current.ClipboardHotkey.Enabled = true;
        using var compact = Create(HotkeySlot.Compact);
        using var clipboard = Create(HotkeySlot.Clipboard);
        HotkeyController.Link(compact, clipboard);

        Assert.False(clipboard.TrySetHotkey(CtrlAlt, 'X'));

        Assert.True(clipboard.IsSiblingConflict);
        Assert.Equal(HotkeyRegistration.Conflict, clipboard.Status);
        Assert.Equal('C', clipboard.Key);
        Assert.Equal((CtrlAlt, (int)'C'), _hotkey.Registered[2]);
        Assert.True(compact.IsUsedBySibling(CtrlAlt, 'C'));
    }

    [Fact]
    public void Linked_SiblingDisabled_StillRefused_OtherCombinationAccepted()
    {
        using var compact = Create(HotkeySlot.Compact);
        using var clipboard = Create(HotkeySlot.Clipboard); // off
        HotkeyController.Link(compact, clipboard);

        Assert.False(compact.TrySetHotkey(CtrlAlt, 'C'));
        Assert.True(compact.IsSiblingConflict);

        Assert.True(compact.TrySetHotkey(CtrlAlt, 'K'));
        Assert.False(compact.IsSiblingConflict);
        Assert.Equal((CtrlAlt, (int)'K'), _hotkey.Registered[1]);
    }

    [Fact]
    public void Link_Self_Throws()
    {
        using var compact = Create(HotkeySlot.Compact);
        Assert.Throws<ArgumentException>(() => HotkeyController.Link(compact, compact));
    }
}
