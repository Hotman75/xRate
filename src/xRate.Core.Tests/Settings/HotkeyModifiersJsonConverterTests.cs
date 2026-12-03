using System.Text.Json;
using xRate.Core.Settings;

namespace xRate.Core.Tests.Settings;

/// <summary>Lecture tolérante des modificateurs du raccourci presse-papiers dans preferences.json.</summary>
public class HotkeyModifiersJsonConverterTests
{
    private const HotkeyModifiers Default = HotkeyModifiers.Control | HotkeyModifiers.Alt;

    private static HotkeyModifiers Read(string modifiersJson)
    {
        string json = "{\"ClipboardHotkey\":{\"Enabled\":true,\"Modifiers\":" + modifiersJson + ",\"Key\":67}}";
        var prefs = JsonSerializer.Deserialize(json, PreferencesJsonContext.Default.AppPreferences)!;
        Assert.True(prefs.ClipboardHotkey.Enabled); // le reste du fichier est lu
        return prefs.ClipboardHotkey.Modifiers;
    }

    [Theory]
    [InlineData("\"Alt, Control\"", HotkeyModifiers.Alt | HotkeyModifiers.Control)]
    [InlineData("\"control,shift\"", HotkeyModifiers.Control | HotkeyModifiers.Shift)]
    [InlineData("\"Win\"", HotkeyModifiers.Win)]
    [InlineData("\"None\"", HotkeyModifiers.None)]
    [InlineData("6", HotkeyModifiers.Control | HotkeyModifiers.Shift)]
    public void KnownValues_AreRead(string json, HotkeyModifiers expected) => Assert.Equal(expected, Read(json));

    [Theory]
    [InlineData("\"Alt, Hyper\"")]
    [InlineData("\"3\"")]
    [InlineData("\"\"")]
    [InlineData("\"Alt,\"")]
    [InlineData("1024")]
    [InlineData("-1")]
    [InlineData("1.5")]
    [InlineData("null")]
    [InlineData("true")]
    [InlineData("{\"x\":1}")]
    [InlineData("[1,2]")]
    public void UnknownValues_ReadAsDefault(string json) => Assert.Equal(Default, Read(json));

    [Theory]
    [InlineData(HotkeyModifiers.Alt | HotkeyModifiers.Control)]
    [InlineData(HotkeyModifiers.Shift | HotkeyModifiers.Win)]
    [InlineData(HotkeyModifiers.None)]
    public void RoundTrip_ThroughPreferencesContext(HotkeyModifiers value)
    {
        var prefs = new AppPreferences();
        prefs.ClipboardHotkey.Modifiers = value;

        string json = JsonSerializer.Serialize(prefs, PreferencesJsonContext.Default.AppPreferences);
        var reread = JsonSerializer.Deserialize(json, PreferencesJsonContext.Default.AppPreferences)!;

        Assert.Equal(value, reread.ClipboardHotkey.Modifiers);
    }

    [Fact]
    public void Write_UsesStringEnumText()
    {
        var prefs = new AppPreferences();
        prefs.ClipboardHotkey.Modifiers = HotkeyModifiers.Alt | HotkeyModifiers.Control;

        string json = JsonSerializer.Serialize(prefs, PreferencesJsonContext.Default.AppPreferences);

        Assert.Contains("\"Modifiers\": \"Alt, Control\"", json);
    }
}
