using xRate.Core.Settings;
using xRate.Presentation.Hotkeys;
using xRate.Presentation.Text;

namespace xRate.Presentation.Tests.Hotkeys;

public class HotkeyTextFormatterTests
{
    [Fact]
    public void Default_CtrlAltX() =>
        Assert.Equal("Ctrl + Alt + X", HotkeyTextFormatter.Format(HotkeyModifiers.Control | HotkeyModifiers.Alt, 'X', EnglishAppTexts.Instance));

    [Fact]
    public void AllModifiers_WindowsOrder() =>
        Assert.Equal(
            "Win + Ctrl + Alt + Shift + F5",
            HotkeyTextFormatter.Format(
                HotkeyModifiers.Shift | HotkeyModifiers.Alt | HotkeyModifiers.Control | HotkeyModifiers.Win, 0x74, EnglishAppTexts.Instance));

    [Fact]
    public void NoModifier_KeyOnly() =>
        Assert.Equal("Space", HotkeyTextFormatter.Format(HotkeyModifiers.None, 0x20, EnglishAppTexts.Instance));

    [Theory]
    [InlineData('A', "A")]
    [InlineData('Z', "Z")]
    [InlineData('0', "0")]
    [InlineData('9', "9")]
    [InlineData(0x70, "F1")]
    [InlineData(0x87, "F24")]
    [InlineData(0x20, "Space")]
    [InlineData(0x0D, "Enter")]
    [InlineData(0x1B, "Esc")]
    [InlineData(0x2E, "Delete")]
    [InlineData(0x26, "Up")]
    [InlineData(0x60, "Num 0")]
    [InlineData(0x6B, "Num +")]
    [InlineData(0xBC, ",")]
    [InlineData(0xE5, "0xE5")]
    public void KeyName_CommonKeys(int key, string expected) =>
        Assert.Equal(expected, HotkeyTextFormatter.KeyName(key));
}
