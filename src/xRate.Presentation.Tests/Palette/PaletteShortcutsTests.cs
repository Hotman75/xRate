using xRate.Presentation.Palette;

namespace xRate.Presentation.Tests.Palette;

/// <summary>Catalog of the row action shortcuts: values of the plan, distinct, never a reserved chord.</summary>
public class PaletteShortcutsTests
{
    [Fact]
    public void Catalog_MatchesThePlan()
    {
        Assert.Equal(CtrlShift(0x43), PaletteShortcuts.CopyRate);       // C
        Assert.Equal(CtrlShift(0x53), PaletteShortcuts.CopySentence);   // S
        Assert.Equal(CtrlShift(0x57), PaletteShortcuts.SwapCurrencies); // W
        Assert.Equal(CtrlShift(0x48), PaletteShortcuts.History);        // H
        Assert.Equal(CtrlShift(0x46), PaletteShortcuts.ToggleFavorite); // F
        Assert.Equal(CtrlShift(0x26), PaletteShortcuts.MoveUp);         // Up
        Assert.Equal(CtrlShift(0x28), PaletteShortcuts.MoveDown);       // Down
        Assert.Equal(CtrlShift(0x41), PaletteShortcuts.CreateAlert);    // A
        Assert.Equal(CtrlShift(0x52), PaletteShortcuts.RefreshRates);   // R
        Assert.Equal(CtrlShift(0x4F), PaletteShortcuts.DesktopApp);     // O
    }

    [Fact]
    public void All_HoldsEveryShortcutOnce()
    {
        Assert.Equal(10, PaletteShortcuts.All.Count);
        Assert.Equal(PaletteShortcuts.All.Count, PaletteShortcuts.All.Distinct().Count());
    }

    [Fact]
    public void All_NeverUsesAReservedChord()
    {
        Assert.Empty(PaletteShortcuts.All.Intersect(PaletteShortcuts.Reserved));
    }

    [Fact]
    public void All_AreCtrlShiftWithoutAlt()
    {
        Assert.All(PaletteShortcuts.All, s => Assert.True(s.Ctrl && s.Shift && !s.Alt, s.ToString()));
    }

    [Fact]
    public void Reserved_CoversTheHostAndSearchBoxChords()
    {
        IReadOnlyList<PaletteShortcut> reserved = PaletteShortcuts.Reserved;
        Assert.Contains(new PaletteShortcut(true, false, false, 0x0D), reserved); // Ctrl+Enter
        Assert.Contains(new PaletteShortcut(true, false, false, 0x4B), reserved); // Ctrl+K
        Assert.Contains(new PaletteShortcut(false, false, true, 0x25), reserved); // Alt+Left
        Assert.Contains(new PaletteShortcut(false, false, false, 0x09), reserved); // Tab
        Assert.Contains(new PaletteShortcut(true, false, true, 0x58), reserved); // Ctrl+Alt+X
        Assert.Contains(new PaletteShortcut(true, false, true, 0x43), reserved); // Ctrl+Alt+C
        Assert.Contains(new PaletteShortcut(true, false, false, 0x43), reserved); // Ctrl+C (search box)
        for (int key = 0x31; key <= 0x39; key++) Assert.Contains(new PaletteShortcut(false, false, true, key), reserved); // Alt+1…9
    }

    private static PaletteShortcut CtrlShift(int key) => new(Ctrl: true, Shift: true, Alt: false, key);
}
