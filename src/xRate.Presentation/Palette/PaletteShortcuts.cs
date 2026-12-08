namespace xRate.Presentation.Palette;

/// <summary>
/// Shortcuts of the palette row actions (context menu), and the chords the Command Palette or its search box already
/// use, which no action may take. The first entry of a menu never gets a shortcut: Ctrl+Enter runs it.
/// </summary>
public static class PaletteShortcuts
{
    // Windows virtual-key codes.
    private const int VkBack = 0x08;
    private const int VkTab = 0x09;
    private const int VkEnter = 0x0D;
    private const int VkEnd = 0x23;
    private const int VkHome = 0x24;
    private const int VkLeft = 0x25;
    private const int VkUp = 0x26;
    private const int VkRight = 0x27;
    private const int VkDown = 0x28;
    private const int VkDelete = 0x2E;
    private const int Vk1 = 0x31;
    private const int VkA = 0x41;
    private const int VkC = 0x43;
    private const int VkF = 0x46;
    private const int VkH = 0x48;
    private const int VkK = 0x4B;
    private const int VkO = 0x4F;
    private const int VkR = 0x52;
    private const int VkS = 0x53;
    private const int VkV = 0x56;
    private const int VkW = 0x57;
    private const int VkX = 0x58;
    private const int VkY = 0x59;
    private const int VkZ = 0x5A;

    /// <summary>Copy rate: Ctrl+Shift+C.</summary>
    public static PaletteShortcut CopyRate { get; } = PaletteShortcut.CtrlShift(VkC);

    /// <summary>Copy sentence: Ctrl+Shift+S.</summary>
    public static PaletteShortcut CopySentence { get; } = PaletteShortcut.CtrlShift(VkS);

    /// <summary>Swap currencies: Ctrl+Shift+W.</summary>
    public static PaletteShortcut SwapCurrencies { get; } = PaletteShortcut.CtrlShift(VkW);

    /// <summary>History: Ctrl+Shift+H.</summary>
    public static PaletteShortcut History { get; } = PaletteShortcut.CtrlShift(VkH);

    /// <summary>Add to favorites / Remove from favorites: Ctrl+Shift+F.</summary>
    public static PaletteShortcut ToggleFavorite { get; } = PaletteShortcut.CtrlShift(VkF);

    /// <summary>Move up: Ctrl+Shift+Up.</summary>
    public static PaletteShortcut MoveUp { get; } = PaletteShortcut.CtrlShift(VkUp);

    /// <summary>Move down: Ctrl+Shift+Down.</summary>
    public static PaletteShortcut MoveDown { get; } = PaletteShortcut.CtrlShift(VkDown);

    /// <summary>Create alert: Ctrl+Shift+A.</summary>
    public static PaletteShortcut CreateAlert { get; } = PaletteShortcut.CtrlShift(VkA);

    /// <summary>Refresh rates: Ctrl+Shift+R.</summary>
    public static PaletteShortcut RefreshRates { get; } = PaletteShortcut.CtrlShift(VkR);

    /// <summary>Desktop App: Ctrl+Shift+O.</summary>
    public static PaletteShortcut DesktopApp { get; } = PaletteShortcut.CtrlShift(VkO);

    /// <summary>Every shortcut of the catalog (distinct).</summary>
    public static IReadOnlyList<PaletteShortcut> All { get; } =
    [
        CopyRate, CopySentence, SwapCurrencies, History, ToggleFavorite, MoveUp, MoveDown, CreateAlert, RefreshRates, DesktopApp,
    ];

    /// <summary>
    /// Chords taken by the Command Palette (Ctrl+Enter, Ctrl+K, Alt+1…9, Alt+Left, Tab, Ctrl+Alt+X / C) or by the
    /// editing of its search box (Ctrl+A, C, V, X, Z, Y, word moves and deletions).
    /// </summary>
    public static IReadOnlyList<PaletteShortcut> Reserved { get; } = BuildReserved();

    private static PaletteShortcut[] BuildReserved()
    {
        var reserved = new List<PaletteShortcut>
        {
            Ctrl(VkEnter),
            Ctrl(VkK),
            new(Ctrl: false, Shift: false, Alt: true, VkLeft),
            new(Ctrl: false, Shift: false, Alt: false, VkTab),
            new(Ctrl: false, Shift: true, Alt: false, VkTab),
            new(Ctrl: true, Shift: false, Alt: true, VkX),
            new(Ctrl: true, Shift: false, Alt: true, VkC),
        };
        for (int key = Vk1; key < Vk1 + 9; key++) reserved.Add(new PaletteShortcut(Ctrl: false, Shift: false, Alt: true, key));
        foreach (int key in new[] { VkA, VkC, VkV, VkX, VkZ, VkY, VkBack, VkDelete, VkLeft, VkRight, VkHome, VkEnd })
        {
            reserved.Add(Ctrl(key));
        }
        return [.. reserved];

        static PaletteShortcut Ctrl(int key) => new(Ctrl: true, Shift: false, Alt: false, key);
    }
}
