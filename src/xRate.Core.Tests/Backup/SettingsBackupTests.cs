using System.Text.Json.Nodes;
using xRate.Core.Alerts;
using xRate.Core.Backup;
using xRate.Core.Settings;

namespace xRate.Core.Tests.Backup;

/// <summary>Settings backup (xrate-backup.json).</summary>
public class SettingsBackupTests
{
    private readonly SettingsBackup _backup = new();

    private static RateAlert Alert(string @base = "EUR", string quote = "USD", double threshold = 1.2) =>
        new(Guid.NewGuid(), @base, quote, AlertDirection.Above, threshold, true, true, null, null);

    private static AppPreferences Sample() => new()
    {
        SourceCurrency = "GBP",
        Favorites = ["USD", "JPY", "CHF"],
        SelectedFavorite = "JPY",
        Theme = AppTheme.Dark,
        UseWindowsAccent = true,
        ShowSparklines = false,
        ShowHistoryChart = false,
        Fees = new FeePreferences { Enabled = true, Percent = 2.5, Preset = FeePreset.Bank },
        CustomRates = [new CustomRatePreference { Base = "EUR", Quote = "USD", Rate = 1.25 }],
        CopyDecimalSeparator = CopyDecimalSeparator.Comma,
        // Never backed up:
        LastAmountText = "123",
        LanguageOverride = "fr",
        MainPlacement = new WindowPlacement(),
        KeepConversionHistory = false,
        StayInTray = true,
    };

    [Fact]
    public void RoundTrip_KeepsTheBackedUpFields()
    {
        var alert = Alert();
        var json = _backup.Export(Sample(), [alert]);

        var document = _backup.Import(json);

        Assert.NotNull(document);
        var p = document.Preferences;
        Assert.Equal("GBP", p.SourceCurrency);
        Assert.Equal(["USD", "JPY", "CHF"], p.Favorites);
        Assert.Equal("JPY", p.SelectedFavorite);
        Assert.Equal(AppTheme.Dark, p.Theme);
        Assert.True(p.UseWindowsAccent);
        Assert.False(p.ShowSparklines);
        Assert.False(p.ShowHistoryChart);
        Assert.True(p.Fees.Enabled);
        Assert.Equal(2.5, p.Fees.Percent);
        Assert.Equal(FeePreset.Bank, p.Fees.Preset);
        var rate = Assert.Single(p.CustomRates);
        Assert.Equal(("EUR", "USD", 1.25), (rate.Base, rate.Quote, rate.Rate));
        Assert.Equal(CopyDecimalSeparator.Comma, p.CopyDecimalSeparator);
        Assert.Equal(alert, Assert.Single(document.Alerts));
    }

    [Theory]
    [InlineData("\"Period\"", CopyDecimalSeparator.Period)]
    [InlineData("\"comma\"", CopyDecimalSeparator.Comma)]
    [InlineData("\"Semicolon\"", CopyDecimalSeparator.Automatic)]
    [InlineData("\"1\"", CopyDecimalSeparator.Automatic)]
    public void Import_CopyDecimalSeparator_IsReadWithTolerance(string value, CopyDecimalSeparator expected)
    {
        string json = $$"""{ "Format": "{{BackupFile.FormatName}}", "Preferences": { "SourceCurrency": "GBP", "CopyDecimalSeparator": {{value}} } }""";

        var document = _backup.Import(json);

        Assert.NotNull(document);
        Assert.Equal(expected, document.Preferences.CopyDecimalSeparator);
        Assert.Equal("GBP", document.Preferences.SourceCurrency);
    }

    [Fact]
    public void Import_WithoutCopyDecimalSeparator_KeepsAutomatic()
    {
        string json = $$"""{ "Format": "{{BackupFile.FormatName}}", "Preferences": { "SourceCurrency": "GBP" } }""";

        Assert.Equal(CopyDecimalSeparator.Automatic, _backup.Import(json)!.Preferences.CopyDecimalSeparator);
    }

    [Fact]
    public void Export_ExcludesPlacementShortcutsAndLocalState()
    {
        var json = _backup.Export(Sample(), []);
        var root = JsonNode.Parse(json)!.AsObject();
        var preferences = root["Preferences"]!.AsObject();

        Assert.Equal("xRate.backup", root["Format"]!.GetValue<string>());
        Assert.Equal(1, root["Version"]!.GetValue<int>());
        foreach (var excluded in new[]
        {
            "MainPlacement", "Compact", "ClipboardHotkey", "QuickConvertHotkey", "LanguageOverride", "LastAmountText",
            "KeepConversionHistory", "StayInTray", "Onboarding", "Rating", "SchemaVersion", "ChartRange",
        })
        {
            Assert.False(preferences.ContainsKey(excluded), excluded);
        }
        Assert.DoesNotContain("settings", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Import_FieldsOutsideTheBackup_KeepTheirDefaults()
    {
        var p = _backup.Import(_backup.Export(Sample(), []))!.Preferences;
        var defaults = new AppPreferences();

        Assert.Null(p.MainPlacement);
        Assert.Equal(defaults.KeepConversionHistory, p.KeepConversionHistory);
        Assert.Equal(defaults.LastAmountText, p.LastAmountText);
        Assert.Equal(defaults.LanguageOverride, p.LanguageOverride);
        Assert.Equal(defaults.StayInTray, p.StayInTray);
        Assert.Equal(defaults.QuickConvertHotkey.Enabled, p.QuickConvertHotkey.Enabled);
        Assert.Equal(defaults.QuickConvertHotkey.Modifiers, p.QuickConvertHotkey.Modifiers);
        Assert.Equal(defaults.QuickConvertHotkey.Key, p.QuickConvertHotkey.Key);
    }

    [Fact]
    public void Import_SanitizesThePreferences()
    {
        const string json = """
            {
              "Format": "xRate.backup",
              "Version": 1,
              "Preferences": {
                "SourceCurrency": "gbp",
                "Favorites": ["usd", "USD", "??", "jpy"],
                "Fees": { "Enabled": true, "Percent": 99, "Preset": "Custom" },
                "CustomRates": [ { "Base": "EUR", "Quote": "EUR", "Rate": 1 }, { "Base": "EUR", "Quote": "USD", "Rate": -1 } ]
              }
            }
            """;

        var p = _backup.Import(json)!.Preferences;

        Assert.Equal("GBP", p.SourceCurrency);
        Assert.Equal(["USD", "JPY"], p.Favorites);
        Assert.Equal(FeePreferences.MaxPercent, p.Fees.Percent);
        Assert.Empty(p.CustomRates);
    }

    [Fact]
    public void Import_DropsInvalidAndDuplicateAlerts()
    {
        var valid = Alert();
        var json = _backup.Export(new AppPreferences(), [valid, valid, Alert("EUR", "EUR"), Alert(threshold: -1)]);

        var alerts = _backup.Import(json)!.Alerts;

        Assert.Equal(valid, Assert.Single(alerts));
    }

    [Fact]
    public void Import_UnknownFeePreset_ReadsAsCustom()
    {
        const string json = """
            { "Format": "xRate.backup", "Version": 1,
              "Preferences": { "SourceCurrency": "USD", "Fees": { "Enabled": true, "Percent": 1.5, "Preset": "Amex" } } }
            """;

        var p = _backup.Import(json)!.Preferences;

        Assert.Equal("USD", p.SourceCurrency);
        Assert.Equal(FeePreset.Custom, p.Fees.Preset);
        Assert.Equal(1.5, p.Fees.Percent);
    }

    [Fact]
    public void Import_AcceptsALeadingBom() =>
        Assert.NotNull(_backup.Import("﻿" + _backup.Export(Sample(), [])));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{\"Format\":\"other\",\"Version\":1}")]
    [InlineData("{\"Format\":\"xRate.backup\",\"Preferences\":42}")]
    [InlineData("{\"SchemaVersion\":2,\"SourceCurrency\":\"EUR\"}")]
    public void Import_InvalidContent_GivesNull(string json) => Assert.Null(_backup.Import(json));

    [Fact]
    public void Import_MinimalBackup_GivesTheDefaults()
    {
        var document = _backup.Import("{\"Format\":\"xRate.backup\",\"Version\":1}");

        Assert.NotNull(document);
        Assert.Equal(new AppPreferences().SourceCurrency, document.Preferences.SourceCurrency);
        Assert.Empty(document.Alerts);
    }
}
