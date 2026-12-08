using System.Globalization;
using System.Text.Json;
using xRate.Core.Settings;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Settings;

/// <summary>Quick convert global shortcut preferences: defaults, tolerant JSON reading, sanitization and round-trip.</summary>
public class QuickConvertHotkeyPreferencesTests
{
    private const HotkeyModifiers DefaultModifiers = HotkeyModifiers.Control | HotkeyModifiers.Alt;
    private static readonly DateTimeOffset Start = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);

    private static PreferencesService CreateService(TempDirectory temp) =>
        new(temp.File("preferences.json"), temp.File("settings.json"), new ManualTimeProvider(Start), new RegionInfo("FR"));

    [Fact]
    public void Defaults_OffWithCtrlAltK()
    {
        var prefs = new AppPreferences();

        Assert.NotNull(prefs.QuickConvertHotkey);
        Assert.False(prefs.QuickConvertHotkey.Enabled);
        Assert.Equal(DefaultModifiers, prefs.QuickConvertHotkey.Modifiers);
        Assert.Equal('K', prefs.QuickConvertHotkey.Key);
    }

    [Fact]
    public void OldPreferencesJsonWithoutSection_ReadsAsDefaults()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(temp.File("preferences.json"), """
            {
              "SchemaVersion": 2,
              "SourceCurrency": "USD",
              "Favorites": ["EUR"]
            }
            """);

        var loaded = CreateService(temp).Current;

        Assert.False(loaded.QuickConvertHotkey.Enabled);
        Assert.Equal(DefaultModifiers, loaded.QuickConvertHotkey.Modifiers);
        Assert.Equal('K', loaded.QuickConvertHotkey.Key);
    }

    [Fact]
    public void HandEditedNullOrInvalidSection_IsSanitized()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(temp.File("preferences.json"), """
            {
              "SchemaVersion": 2,
              "QuickConvertHotkey": null
            }
            """);
        var fromNull = CreateService(temp).Current;
        Assert.NotNull(fromNull.QuickConvertHotkey);
        Assert.Equal(DefaultModifiers, fromNull.QuickConvertHotkey.Modifiers);
        Assert.Equal('K', fromNull.QuickConvertHotkey.Key);

        File.WriteAllText(temp.File("preferences.json"), """
            {
              "SchemaVersion": 2,
              "QuickConvertHotkey": { "Enabled": true, "Modifiers": "Alt, Hyper", "Key": 999 }
            }
            """);
        var fromInvalid = CreateService(temp).Current;
        Assert.True(fromInvalid.QuickConvertHotkey.Enabled);
        Assert.Equal(DefaultModifiers, fromInvalid.QuickConvertHotkey.Modifiers);
        Assert.Equal('K', fromInvalid.QuickConvertHotkey.Key);
    }

    [Fact]
    public async Task SaveThenLoad_RoundTripsQuickConvertHotkey()
    {
        using var temp = new TempDirectory();
        var prefs = new AppPreferences
        {
            QuickConvertHotkey = new QuickConvertHotkeyPreferences
            {
                Enabled = true,
                Modifiers = HotkeyModifiers.Control | HotkeyModifiers.Shift,
                Key = 'Q',
            },
        };

        await CreateService(temp).SaveAsync(prefs, TestContext.Current.CancellationToken);
        var loaded = CreateService(temp).Current;

        Assert.True(loaded.QuickConvertHotkey.Enabled);
        Assert.Equal(HotkeyModifiers.Control | HotkeyModifiers.Shift, loaded.QuickConvertHotkey.Modifiers);
        Assert.Equal('Q', loaded.QuickConvertHotkey.Key);
    }

    [Theory]
    [InlineData("\"Alt, Control\"", HotkeyModifiers.Alt | HotkeyModifiers.Control)]
    [InlineData("\"Win, Shift\"", HotkeyModifiers.Win | HotkeyModifiers.Shift)]
    [InlineData("\"Unknown\"", DefaultModifiers)]
    [InlineData("null", DefaultModifiers)]
    public void Modifiers_ReadWithTolerance(string modifiersJson, HotkeyModifiers expected)
    {
        string json = "{\"QuickConvertHotkey\":{\"Enabled\":true,\"Modifiers\":" + modifiersJson + ",\"Key\":75}}";
        var prefs = JsonSerializer.Deserialize(json, PreferencesJsonContext.Default.AppPreferences)!;

        Assert.True(prefs.QuickConvertHotkey.Enabled);
        Assert.Equal(expected, prefs.QuickConvertHotkey.Modifiers);
        Assert.Equal('K', prefs.QuickConvertHotkey.Key);
    }
}
