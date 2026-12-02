using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using xRate.Core.Settings;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Settings;

/// <summary>Phase 7b, Lot 0 : nouveaux champs de preferences.json (frais, taux perso, raccourci presse-papiers, historique).</summary>
public sealed class PreferencesPhase7bTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private string PreferencesPath => _temp.File("preferences.json");

    private PreferencesService Create() =>
        new(PreferencesPath, _temp.File("settings.json"), new ManualTimeProvider(Start), new RegionInfo("FR"));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private void WriteV2(string extra = "") => File.WriteAllText(PreferencesPath, $$"""
        {
          "SchemaVersion": 2,
          "SourceCurrency": "EUR",
          "Favorites": ["USD", "GBP"],
          "SelectedFavorite": "USD",
          "LastAmountText": "100",
          "Theme": "Dark"{{extra}}
        }
        """);

    [Fact]
    public void Defaults_HaveExpectedValues()
    {
        var p = new AppPreferences();

        Assert.Equal(2, AppPreferences.CurrentSchemaVersion);
        Assert.False(p.Fees.Enabled);
        Assert.Equal(0, p.Fees.Percent);
        Assert.Equal(FeePreset.None, p.Fees.Preset);
        Assert.Empty(p.CustomRates);
        Assert.False(p.ClipboardHotkey.Enabled);
        Assert.Equal(HotkeyModifiers.Control | HotkeyModifiers.Alt, p.ClipboardHotkey.Modifiers);
        Assert.Equal('C', p.ClipboardHotkey.Key);
        Assert.False(p.ClipboardHotkey.CopyResult);
        Assert.False(p.ClipboardHotkey.UseSelection);
        Assert.True(p.KeepConversionHistory);
    }

    [Fact]
    public void V2FileWithoutNewFields_LoadsWithDefaults()
    {
        WriteV2();

        var current = Create().Current;

        Assert.Equal(["USD", "GBP"], current.Favorites);
        Assert.Equal(AppTheme.Dark, current.Theme);
        Assert.Equal(2, current.SchemaVersion);
        Assert.False(current.Fees.Enabled);
        Assert.Equal(FeePreset.None, current.Fees.Preset);
        Assert.Empty(current.CustomRates);
        Assert.False(current.ClipboardHotkey.Enabled);
        Assert.Equal('C', current.ClipboardHotkey.Key);
        Assert.True(current.KeepConversionHistory);
        Assert.False(File.Exists(PreferencesPath + ".bak"));
    }

    [Fact]
    public async Task SaveThenLoad_RoundTripsNewFields()
    {
        var prefs = new AppPreferences
        {
            Fees = new FeePreferences { Enabled = true, Percent = 2.5, Preset = FeePreset.Bank },
            CustomRates = [new CustomRatePreference { Base = "EUR", Quote = "USD", Rate = 1.1 }],
            ClipboardHotkey = new ClipboardHotkeyPreferences
            {
                Enabled = true,
                Modifiers = HotkeyModifiers.Win | HotkeyModifiers.Shift,
                Key = 'V',
                CopyResult = true,
                UseSelection = true,
            },
            KeepConversionHistory = false,
        };

        await Create().SaveAsync(prefs, Ct);
        var loaded = Create().Current;

        string expected = JsonSerializer.Serialize(prefs, PreferencesJsonContext.Default.AppPreferences);
        string actual = JsonSerializer.Serialize(loaded, PreferencesJsonContext.Default.AppPreferences);
        Assert.Equal(expected, actual);
        Assert.Equal(2, loaded.SchemaVersion);
        Assert.Contains("\"Preset\": \"Bank\"", File.ReadAllText(PreferencesPath));
    }

    [Fact]
    public void Sanitizer_RepairsNullsAndOutOfRangeValues()
    {
        var p = new AppPreferences
        {
            Fees = null!,
            CustomRates = null!,
            ClipboardHotkey = null!,
        };

        var clean = PreferencesSanitizer.Sanitize(p);

        Assert.NotNull(clean.Fees);
        Assert.NotNull(clean.CustomRates);
        Assert.NotNull(clean.ClipboardHotkey);
        Assert.Equal('C', clean.ClipboardHotkey.Key);

        var q = PreferencesSanitizer.Sanitize(new AppPreferences
        {
            Fees = new FeePreferences { Percent = 99, Preset = (FeePreset)42 },
            ClipboardHotkey = new ClipboardHotkeyPreferences { Key = 0x1234 },
        });
        Assert.Equal(FeePreferences.MaxPercent, q.Fees.Percent);
        Assert.Equal(FeePreset.None, q.Fees.Preset);
        Assert.Equal(ClipboardHotkeyPreferences.DefaultKey, q.ClipboardHotkey.Key);

        var r = PreferencesSanitizer.Sanitize(new AppPreferences { Fees = new FeePreferences { Percent = double.NaN } });
        Assert.Equal(0, r.Fees.Percent);

        var s = PreferencesSanitizer.Sanitize(new AppPreferences { Fees = new FeePreferences { Percent = -80 } });
        Assert.Equal(FeePreferences.MinPercent, s.Fees.Percent);
    }

    [Fact]
    public void Sanitizer_FiltersInvalidAndDuplicateCustomRates()
    {
        var p = new AppPreferences
        {
            CustomRates =
            [
                new CustomRatePreference { Base = "eur", Quote = "usd", Rate = 1.1 },
                null!,
                new CustomRatePreference { Base = "USD", Quote = "EUR", Rate = 0.9 },   // même paire, sens inverse
                new CustomRatePreference { Base = "EUR", Quote = "EUR", Rate = 1 },     // base = cible
                new CustomRatePreference { Base = "GBP", Quote = "USD", Rate = 0 },     // taux nul
                new CustomRatePreference { Base = "GBP", Quote = "USD", Rate = double.PositiveInfinity },
                new CustomRatePreference { Base = "??", Quote = "USD", Rate = 1 },      // code invalide
                new CustomRatePreference { Base = "GBP", Quote = "JPY", Rate = 190 },
            ],
        };

        var clean = PreferencesSanitizer.Sanitize(p).CustomRates;

        Assert.Equal(2, clean.Count);
        Assert.Equal(("EUR", "USD", 1.1), (clean[0].Base, clean[0].Quote, clean[0].Rate));
        Assert.Equal(("GBP", "JPY", 190.0), (clean[1].Base, clean[1].Quote, clean[1].Rate));
    }

    [Fact]
    public void Sanitizer_CapsCustomRates()
    {
        string[] codes = ["USD", "GBP", "JPY", "CHF", "CAD", "AUD", "SEK", "NOK", "DKK", "PLN", "CZK", "HUF"];
        var list = new List<CustomRatePreference>();
        foreach (var b in codes)
        {
            foreach (var q in codes)
            {
                if (string.CompareOrdinal(b, q) < 0) list.Add(new CustomRatePreference { Base = b, Quote = q, Rate = 2 });
            }
        }
        Assert.True(list.Count > AppPreferences.MaxCustomRates);

        var clean = PreferencesSanitizer.Sanitize(new AppPreferences { CustomRates = list }).CustomRates;

        Assert.Equal(AppPreferences.MaxCustomRates, clean.Count);
    }

    [Fact]
    public async Task SharedFavoritesEditor_KeepsNewFields()
    {
        WriteV2(extra: """
            ,
              "Fees": { "Enabled": true, "Percent": 2.5, "Preset": "Bank" },
              "CustomRates": [ { "Base": "EUR", "Quote": "USD", "Rate": 1.1 } ],
              "ClipboardHotkey": { "Enabled": true, "Modifiers": "Control, Alt", "Key": 67, "CopyResult": true, "UseSelection": false },
              "KeepConversionHistory": false
            """);
        var before = (JsonObject)JsonNode.Parse(File.ReadAllText(PreferencesPath))!;

        Assert.Equal(SharedFavoriteEditResult.Added, await new SharedFavoritesEditor(PreferencesPath).AddAsync("JPY", Ct));

        var after = (JsonObject)JsonNode.Parse(File.ReadAllText(PreferencesPath))!;
        foreach (var name in new[] { "Fees", "CustomRates", "ClipboardHotkey", "KeepConversionHistory" })
        {
            Assert.True(JsonNode.DeepEquals(before[name], after[name]), $"Field {name} changed.");
        }

        var current = Create().Current;
        Assert.Equal(["USD", "GBP", "JPY"], current.Favorites);
        Assert.True(current.Fees.Enabled);
        Assert.Equal(2.5, current.Fees.Percent);
        Assert.Equal(FeePreset.Bank, current.Fees.Preset);
        Assert.Single(current.CustomRates);
        Assert.True(current.ClipboardHotkey.Enabled);
        Assert.False(current.KeepConversionHistory);
    }
}
