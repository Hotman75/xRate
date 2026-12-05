using xRate.Presentation.Tests.Localization;

namespace xRate.Presentation.Tests.Palette;

/// <summary>
/// The Toolkit <c>KeyChordHelpers.FromModifiers</c> takes (ctrl, alt, shift, win, vkey, scanCode): a positional call in
/// the record order of <see cref="xRate.Presentation.Palette.PaletteShortcut"/> (Ctrl, Shift, Alt) would swap Shift and
/// Alt. The extension cannot be referenced from the tests: its source is checked instead.
/// </summary>
public class ExtensionKeyChordMapperTests
{
    private static string Source(params string[] path) =>
        File.ReadAllText(Path.Combine([RepoPaths.ExtProject, .. path]));

    [Theory]
    [InlineData("ctrl: shortcut.Ctrl")]
    [InlineData("alt: shortcut.Alt")]
    [InlineData("shift: shortcut.Shift")]
    [InlineData("win: false")]
    [InlineData("vkey: shortcut.VirtualKey")]
    public void Mapper_NamedArguments(string argument) =>
        Assert.Contains(argument, Source("Items", "KeyChordMapper.cs"), StringComparison.Ordinal);

    [Theory]
    [InlineData("IsCritical = action.IsCritical")]
    [InlineData("item.RequestedShortcut = KeyChordMapper.Map(shortcut)")]
    [InlineData("item.TextToSuggest = row.TextToSuggest")]
    public void ListItemFactory_MapsTheRowHints(string statement) =>
        Assert.Contains(statement, Source("Items", "ListItemFactory.cs"), StringComparison.Ordinal);
}
