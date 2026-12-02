using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Hotkeys;
using xRate.Presentation.Tests.Fakes;

namespace xRate.Presentation.Tests.Hotkeys;

/// <summary>
/// Revue phase 7b : préférences donnant la même combinaison aux deux raccourcis de l'app. Le raccourci du mode compact
/// la garde ; celui du presse-papiers affiche un conflit explicite, sans essai auprès de Windows.
/// </summary>
public class HotkeyControllerSiblingTests
{
    private const HotkeyModifiers CtrlAlt = HotkeyModifiers.Control | HotkeyModifiers.Alt;

    private readonly FakeGlobalHotkey _hotkey = new();
    private readonly StubPreferences _preferences = new();

    /// <summary>Ordre de l'app : compact démarré, liaison, puis presse-papiers démarré.</summary>
    private (HotkeyController Compact, HotkeyController Clipboard) CreatePair()
    {
        var compact = new HotkeyController(_hotkey, _preferences, new ImmediateDispatcher(), HotkeySlot.Compact);
        compact.Start();
        var clipboard = new HotkeyController(_hotkey, _preferences, new ImmediateDispatcher(), HotkeySlot.Clipboard);
        HotkeyController.Link(compact, clipboard);
        clipboard.Start();
        return (compact, clipboard);
    }

    private void SameCombination()
    {
        _preferences.Current.ClipboardHotkey.Enabled = true;
        _preferences.Current.ClipboardHotkey.Modifiers = CtrlAlt;
        _preferences.Current.ClipboardHotkey.Key = 'X';
    }

    [Fact]
    public void SameCombinationInPreferences_ClipboardShowsSiblingConflict_WithoutAskingWindows()
    {
        SameCombination();
        var (compact, clipboard) = CreatePair();
        using (compact)
        using (clipboard)
        {
            Assert.Equal(HotkeyRegistration.Registered, compact.Status);
            Assert.Equal(HotkeyRegistration.Conflict, clipboard.Status);
            Assert.True(clipboard.IsSiblingConflict);
            Assert.False(clipboard.IsActive);
            Assert.DoesNotContain(_hotkey.Calls, c => c.StartsWith("Register:2:", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void CompactChangesItsCombination_ClipboardRegisters()
    {
        SameCombination();
        var (compact, clipboard) = CreatePair();
        using (compact)
        using (clipboard)
        {
            Assert.True(compact.TrySetHotkey(CtrlAlt, 'Y'));

            Assert.False(clipboard.IsSiblingConflict);
            Assert.Equal(HotkeyRegistration.Registered, clipboard.Status);
            Assert.Equal((CtrlAlt, (int)'X'), _hotkey.Registered[2]);
        }
    }

    [Fact]
    public void CompactDisabled_ClipboardRegisters()
    {
        SameCombination();
        var (compact, clipboard) = CreatePair();
        using (compact)
        using (clipboard)
        {
            compact.SetEnabled(false);

            Assert.False(clipboard.IsSiblingConflict);
            Assert.Equal(HotkeyRegistration.Registered, clipboard.Status);
        }
    }

    [Fact]
    public void ExternalChangeToTheSameCombination_ClipboardReleasesIt()
    {
        _preferences.Current.ClipboardHotkey.Enabled = true;
        var (compact, clipboard) = CreatePair();
        using (compact)
        using (clipboard)
        {
            Assert.Equal(HotkeyRegistration.Registered, clipboard.Status);

            _preferences.ChangeExternally(p => p.ClipboardHotkey.Key = 'X');

            Assert.True(clipboard.IsSiblingConflict);
            Assert.False(_hotkey.Registered.ContainsKey(2));
            Assert.Equal((CtrlAlt, (int)'X'), _hotkey.Registered[1]);
        }
    }
}
