using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Hotkeys;
using xRate.Presentation.Tests.Fakes;

namespace xRate.Presentation.Tests.Hotkeys;

/// <summary>
/// Third global shortcut (<see cref="HotkeySlot.QuickConvert"/>, id 3, Ctrl+Alt+K) and N-sibling linking across
/// Compact (id 1), Clipboard (id 2) and QuickConvert (id 3): refusal, deterministic lowest-id yielding,
/// cascading release and freedom from recursion loops.
/// </summary>
public class HotkeyControllerThreeSiblingsTests
{
    private const HotkeyModifiers CtrlAlt = HotkeyModifiers.Control | HotkeyModifiers.Alt;

    private readonly FakeGlobalHotkey _hotkey = new();
    private readonly StubPreferences _preferences = new();

    private (HotkeyController Compact, HotkeyController Clipboard, HotkeyController QuickConvert) CreateTrio(bool sequentialLink = false)
    {
        var compact = new HotkeyController(_hotkey, _preferences, new ImmediateDispatcher(), HotkeySlot.Compact);
        compact.Start();
        var clipboard = new HotkeyController(_hotkey, _preferences, new ImmediateDispatcher(), HotkeySlot.Clipboard);
        var quick = new HotkeyController(_hotkey, _preferences, new ImmediateDispatcher(), HotkeySlot.QuickConvert);
        if (sequentialLink)
        {
            HotkeyController.Link(compact, clipboard);
            HotkeyController.Link(compact, quick);
        }
        else
        {
            HotkeyController.Link(compact, clipboard, quick);
        }
        clipboard.Start();
        quick.Start();
        return (compact, clipboard, quick);
    }

    [Fact]
    public void QuickConvertSlot_OffByDefault_CtrlAltK_Id3()
    {
        using var quick = new HotkeyController(_hotkey, _preferences, new ImmediateDispatcher(), HotkeySlot.QuickConvert);
        quick.Start();

        Assert.Equal(3, quick.Slot.Id);
        Assert.False(quick.IsEnabled);
        Assert.Null(quick.Status);
        Assert.Equal(CtrlAlt, quick.Modifiers);
        Assert.Equal('K', quick.Key);
        Assert.Equal('K', quick.DefaultKey);
        Assert.Empty(_hotkey.Registered);
    }

    [Fact]
    public void QuickConvertSlot_Enabled_RegistersWithId3_AndRaisesPressedForId3Only()
    {
        _preferences.Current.QuickConvertHotkey.Enabled = true;
        using var quick = new HotkeyController(_hotkey, _preferences, new ImmediateDispatcher(), HotkeySlot.QuickConvert);
        quick.Start();
        int pressed = 0;
        quick.Pressed += (_, _) => pressed++;

        _hotkey.Press(1);
        _hotkey.Press(2);
        _hotkey.Press(3);

        Assert.Equal(HotkeyRegistration.Registered, quick.Status);
        Assert.Equal((CtrlAlt, (int)'K'), _hotkey.Registered[3]);
        Assert.Equal(1, pressed);
    }

    [Fact]
    public void QuickConvertSlot_FollowsPreferences_AndResetToDefaultRestoresCtrlAltK()
    {
        using var quick = new HotkeyController(_hotkey, _preferences, new ImmediateDispatcher(), HotkeySlot.QuickConvert);
        quick.Start();

        _preferences.ChangeExternally(p =>
        {
            p.QuickConvertHotkey.Enabled = true;
            p.QuickConvertHotkey.Key = 'Q';
        });

        Assert.True(quick.IsEnabled);
        Assert.Equal((CtrlAlt, (int)'Q'), _hotkey.Registered[3]);

        Assert.True(quick.ResetToDefault());
        Assert.Equal('K', quick.Key);
        Assert.Equal((CtrlAlt, (int)'K'), _hotkey.Registered[3]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ThreeSiblings_EachRefusesCombinationHeldByEitherOther_EvenDisabled(bool sequentialLink)
    {
        var (compact, clipboard, quick) = CreateTrio(sequentialLink);
        using (compact)
        using (clipboard)
        using (quick)
        {
            // Compact (on: X) refuses both disabled siblings (C, K).
            Assert.False(compact.TrySetHotkey(CtrlAlt, 'C'));
            Assert.True(compact.IsSiblingConflict);
            Assert.False(compact.TrySetHotkey(CtrlAlt, 'K'));
            Assert.True(compact.IsSiblingConflict);

            // Clipboard (off: C) refuses Compact (X) and QuickConvert (K).
            Assert.False(clipboard.TrySetHotkey(CtrlAlt, 'X'));
            Assert.True(clipboard.IsSiblingConflict);
            Assert.False(clipboard.TrySetHotkey(CtrlAlt, 'K'));
            Assert.True(clipboard.IsSiblingConflict);

            // QuickConvert (off: K) refuses Compact (X) and Clipboard (C).
            Assert.False(quick.TrySetHotkey(CtrlAlt, 'X'));
            Assert.True(quick.IsSiblingConflict);
            Assert.False(quick.TrySetHotkey(CtrlAlt, 'C'));
            Assert.True(quick.IsSiblingConflict);

            Assert.True(quick.IsUsedBySibling(CtrlAlt, 'X'));
            Assert.True(quick.IsUsedBySibling(CtrlAlt, 'C'));
            Assert.False(quick.IsUsedBySibling(CtrlAlt, 'Q'));
        }
    }

    [Fact]
    public void AllThreeSameCombinationInPreferences_LowestIdWins_AndCascadesDeterministicallyOnRelease()
    {
        _preferences.Current.ClipboardHotkey.Enabled = true;
        _preferences.Current.ClipboardHotkey.Key = 'X';
        _preferences.Current.QuickConvertHotkey.Enabled = true;
        _preferences.Current.QuickConvertHotkey.Key = 'X';

        var (compact, clipboard, quick) = CreateTrio();
        using (compact)
        using (clipboard)
        using (quick)
        {
            // Only id 1 registers; ids 2 and 3 yield without calling Windows.
            Assert.Equal(HotkeyRegistration.Registered, compact.Status);
            Assert.True(compact.IsActive);
            Assert.True(clipboard.IsSiblingConflict);
            Assert.False(clipboard.IsActive);
            Assert.True(quick.IsSiblingConflict);
            Assert.False(quick.IsActive);
            Assert.DoesNotContain(_hotkey.Calls, c => c.StartsWith("Register:2:", StringComparison.Ordinal));
            Assert.DoesNotContain(_hotkey.Calls, c => c.StartsWith("Register:3:", StringComparison.Ordinal));

            // Id 1 releases -> id 2 takes over; id 3 keeps yielding to id 2.
            compact.SetEnabled(false);
            Assert.False(clipboard.IsSiblingConflict);
            Assert.Equal(HotkeyRegistration.Registered, clipboard.Status);
            Assert.Equal((CtrlAlt, (int)'X'), _hotkey.Registered[2]);
            Assert.True(quick.IsSiblingConflict);
            Assert.False(quick.IsActive);

            // Id 2 changes combination -> id 3 finally registers.
            Assert.True(clipboard.TrySetHotkey(CtrlAlt, 'V'));
            Assert.False(quick.IsSiblingConflict);
            Assert.Equal(HotkeyRegistration.Registered, quick.Status);
            Assert.Equal((CtrlAlt, (int)'X'), _hotkey.Registered[3]);
        }
    }

    [Fact]
    public void HigherIdRegisteredFirst_LowerIdEnabledLater_EvictsHigherId()
    {
        _preferences.Current.Compact.HotkeyEnabled = false;
        _preferences.Current.QuickConvertHotkey.Enabled = true;
        _preferences.Current.QuickConvertHotkey.Key = 'X';

        var (compact, clipboard, quick) = CreateTrio();
        using (compact)
        using (clipboard)
        using (quick)
        {
            Assert.True(quick.IsActive);
            Assert.Equal((CtrlAlt, (int)'X'), _hotkey.Registered[3]);

            compact.SetEnabled(true);

            Assert.True(compact.IsActive);
            Assert.Equal((CtrlAlt, (int)'X'), _hotkey.Registered[1]);
            Assert.False(quick.IsActive);
            Assert.True(quick.IsSiblingConflict);
            Assert.Equal(HotkeyRegistration.Conflict, quick.Status);
            Assert.False(_hotkey.Registered.ContainsKey(3));
        }
    }

    [Fact]
    public void ExternalMove_EvictsNewTargetAndFreesOldWaitingSibling_WithoutRecursion()
    {
        // Compact holds X, Clipboard waits on X, QuickConvert holds K.
        _preferences.Current.ClipboardHotkey.Enabled = true;
        _preferences.Current.ClipboardHotkey.Key = 'X';
        _preferences.Current.QuickConvertHotkey.Enabled = true;
        _preferences.Current.QuickConvertHotkey.Key = 'K';

        var (compact, clipboard, quick) = CreateTrio();
        using (compact)
        using (clipboard)
        using (quick)
        {
            Assert.True(compact.IsActive);
            Assert.True(clipboard.IsSiblingConflict);
            Assert.True(quick.IsActive);

            // Compact moves externally from X to K -> QuickConvert yields K, Compact takes K, Clipboard takes X.
            _preferences.ChangeExternally(p => p.Compact.HotkeyKey = 'K');

            Assert.True(compact.IsActive);
            Assert.Equal((CtrlAlt, (int)'K'), _hotkey.Registered[1]);
            Assert.True(clipboard.IsActive);
            Assert.False(clipboard.IsSiblingConflict);
            Assert.Equal((CtrlAlt, (int)'X'), _hotkey.Registered[2]);
            Assert.False(quick.IsActive);
            Assert.True(quick.IsSiblingConflict);
            Assert.False(_hotkey.Registered.ContainsKey(3));
        }
    }

    [Fact]
    public void ExternalMoveIntoConflict_FreesOldCombinationForWaitingSibling()
    {
        // Compact holds X, Clipboard holds A, QuickConvert waits on A.
        _preferences.Current.ClipboardHotkey.Enabled = true;
        _preferences.Current.ClipboardHotkey.Key = 'A';
        _preferences.Current.QuickConvertHotkey.Enabled = true;
        _preferences.Current.QuickConvertHotkey.Key = 'A';

        var (compact, clipboard, quick) = CreateTrio();
        using (compact)
        using (clipboard)
        using (quick)
        {
            Assert.True(clipboard.IsActive);
            Assert.True(quick.IsSiblingConflict);

            // Clipboard moves to X, where it yields to Compact: A is free for QuickConvert.
            _preferences.ChangeExternally(p => p.ClipboardHotkey.Key = 'X');

            Assert.True(compact.IsActive);
            Assert.True(clipboard.IsSiblingConflict);
            Assert.False(clipboard.IsActive);
            Assert.False(quick.IsSiblingConflict);
            Assert.Equal((CtrlAlt, (int)'A'), _hotkey.Registered[3]);
        }
    }

    [Fact]
    public void RetryingYieldedCombination_StaysInSiblingConflict()
    {
        _preferences.Current.QuickConvertHotkey.Enabled = true;
        _preferences.Current.QuickConvertHotkey.Key = 'X';

        var (compact, clipboard, quick) = CreateTrio();
        using (compact)
        using (clipboard)
        using (quick)
        {
            Assert.True(quick.IsSiblingConflict);

            Assert.False(quick.TrySetHotkey(CtrlAlt, 'X'));

            Assert.True(quick.IsSiblingConflict);
            Assert.Equal(HotkeyRegistration.Conflict, quick.Status);
            Assert.False(quick.IsActive);
        }
    }

    [Fact]
    public void DisposeHoldingSibling_LetsWaitingSiblingRegister()
    {
        _preferences.Current.QuickConvertHotkey.Enabled = true;
        _preferences.Current.QuickConvertHotkey.Key = 'X';

        var (compact, clipboard, quick) = CreateTrio();
        using (clipboard)
        using (quick)
        {
            Assert.True(quick.IsSiblingConflict);

            compact.Dispose();

            Assert.False(quick.IsSiblingConflict);
            Assert.True(quick.IsActive);
            Assert.Equal((CtrlAlt, (int)'X'), _hotkey.Registered[3]);
        }
    }

    [Fact]
    public void LinkParams_InvalidArguments_Throw()
    {
        using var a = new HotkeyController(_hotkey, _preferences, new ImmediateDispatcher(), HotkeySlot.Compact);
        using var b = new HotkeyController(_hotkey, _preferences, new ImmediateDispatcher(), HotkeySlot.Clipboard);

        Assert.Throws<ArgumentNullException>(() => HotkeyController.Link((HotkeyController[])null!));
        Assert.Throws<ArgumentNullException>(() => HotkeyController.Link(a, null!, b));
        Assert.Throws<ArgumentException>(() => HotkeyController.Link(a, b, a));
    }
}
