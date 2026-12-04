using System.Globalization;
using System.Text.Json;
using xRate.Core.History;
using xRate.Core.Settings;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Settings;

public class PreferencesServiceTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    private static PreferencesService Create(TempDirectory temp, ManualTimeProvider? clock = null, string region = "FR") =>
        new(temp.File("preferences.json"), temp.File("settings.json"), clock ?? new ManualTimeProvider(Start), new RegionInfo(region));

    [Fact]
    public void Defaults_HaveExpectedValues()
    {
        var p = new AppPreferences();

        Assert.Equal(AppPreferences.CurrentSchemaVersion, p.SchemaVersion);
        Assert.Equal("EUR", p.SourceCurrency);
        Assert.Empty(p.Favorites);
        Assert.Null(p.SelectedFavorite);
        Assert.True(p.ShowSparklines);
        Assert.True(p.ShowHistoryChart);
        Assert.False(p.IsChartExpanded);
        Assert.Equal(HistoryRange.Month, p.ChartRange);
        Assert.Equal(AppTheme.System, p.Theme);
        Assert.False(p.UseWindowsAccent);
        Assert.Null(p.MainPlacement);
        Assert.Null(p.LanguageOverride);
        Assert.Equal(3, p.Compact.RowCount);
        Assert.Equal(HotkeyModifiers.Control | HotkeyModifiers.Alt, p.Compact.HotkeyModifiers);
        Assert.Equal('X', p.Compact.HotkeyKey);
        Assert.True(p.Compact.AlwaysOnTop);
        Assert.False(p.StayInTray);
        Assert.False(p.Onboarding.Completed);
        Assert.Null(p.Rating.PromptedUtc);
    }

    [Fact]
    public void MissingFiles_UseRegionalDefaults()
    {
        using var temp = new TempDirectory();

        var current = Create(temp, region: "JP").Current;

        Assert.Equal("JPY", current.SourceCurrency);
        Assert.Equal(["USD", "EUR", "CNY"], current.Favorites);
        Assert.False(File.Exists(temp.File("settings.json")));
    }

    [Fact]
    public async Task SaveThenLoad_RoundTripsAllValues()
    {
        using var temp = new TempDirectory();
        var prefs = new AppPreferences
        {
            SourceCurrency = "GBP",
            Favorites = ["USD", "JPY", "CHF"],
            SelectedFavorite = "JPY",
            LastAmountText = "12,5",
            ShowSparklines = false,
            ShowHistoryChart = false,
            IsChartExpanded = true, // non-default since R3 (collapsed by default): an existing file keeps its value
            ChartRange = HistoryRange.FiveYears,
            Theme = AppTheme.Dark,
            UseWindowsAccent = true,
            MainPlacement = new WindowPlacement { X = 10, Y = 20, Width = 440, Height = 744 },
            LanguageOverride = "ja",
            Compact = new CompactPreferences
            {
                RowCount = 5,
                HotkeyEnabled = false,
                HotkeyModifiers = HotkeyModifiers.Win | HotkeyModifiers.Shift,
                HotkeyKey = 'C',
                Placement = new WindowPlacement { X = -5, Y = 3, Width = 300, Height = 200 },
                AlwaysOnTop = false
            },
            StayInTray = true,
            Onboarding = new OnboardingState { Completed = true },
            Rating = new RatingState
            {
                ConversionCount = 7,
                ActiveDays = 2,
                PromptedUtc = new DateTime(2026, 11, 1, 8, 0, 0, DateTimeKind.Utc),
                LastActiveDay = new DateOnly(2026, 11, 29)
            }
        };

        await Create(temp).SaveAsync(prefs, TestContext.Current.CancellationToken);
        var loaded = Create(temp).Current;

        string expected = JsonSerializer.Serialize(prefs, PreferencesJsonContext.Default.AppPreferences);
        string actual = JsonSerializer.Serialize(loaded, PreferencesJsonContext.Default.AppPreferences);
        Assert.Equal(expected, actual);
        Assert.Equal(DateTimeKind.Utc, loaded.Rating.PromptedUtc!.Value.Kind);
    }

    [Fact]
    public async Task Save_WritesChartExpandedEvenAtDefault()
    {
        // R3: the default became false; the value is always written, so a file saved before keeps its own.
        using var temp = new TempDirectory();

        await Create(temp).SaveAsync(new AppPreferences(), TestContext.Current.CancellationToken);

        string json = File.ReadAllText(temp.File("preferences.json"));
        Assert.Contains("\"IsChartExpanded\": false", json);
    }

    [Fact]
    public async Task Save_WritesIndentedJsonWithEnumsAsStrings()
    {
        using var temp = new TempDirectory();

        await Create(temp).SaveAsync(new AppPreferences { Theme = AppTheme.Dark, ChartRange = HistoryRange.Year },
            TestContext.Current.CancellationToken);

        string json = File.ReadAllText(temp.File("preferences.json"));
        Assert.Contains("\n", json);
        Assert.Contains("\"Theme\": \"Dark\"", json);
        Assert.Contains("\"ChartRange\": \"Year\"", json);
        Assert.Contains("\"HotkeyModifiers\": \"Alt, Control\"", json);
    }

    [Fact]
    public async Task Save_UpdatesCurrentAndRaisesChanged()
    {
        using var temp = new TempDirectory();
        var service = Create(temp);
        int changed = 0;
        service.Changed += (_, _) => changed++;
        var prefs = new AppPreferences { SourceCurrency = "USD" };

        await service.SaveAsync(prefs, TestContext.Current.CancellationToken);

        Assert.Same(prefs, service.Current);
        Assert.Equal(1, changed);
    }

    [Fact]
    public void CorruptFile_FallsBackToDefaultsAndKeepsBackup()
    {
        using var temp = new TempDirectory();
        const string garbage = "{ \"SourceCurrency\": \"USD\", oops";
        File.WriteAllText(temp.File("preferences.json"), garbage);

        var service = Create(temp, region: "US");
        var current = service.Current;

        Assert.Equal("USD", current.SourceCurrency);
        Assert.Equal(["EUR", "GBP", "CAD"], current.Favorites);
        Assert.Equal(garbage, File.ReadAllText(service.BackupPath));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("")]
    [InlineData("[1, 2]")]
    [InlineData("{ \"Favorites\": 5 }")]   // phase 11 : remplace { "Theme": "Neon" }, désormais lu comme System (AppThemeJsonConverter)
    public void InvalidContent_FallsBackToDefaults(string content)
    {
        using var temp = new TempDirectory();
        File.WriteAllText(temp.File("preferences.json"), content);

        var current = Create(temp).Current;

        Assert.Equal("EUR", current.SourceCurrency);
        Assert.Equal(["USD", "GBP", "CHF"], current.Favorites);
        Assert.True(File.Exists(temp.File("preferences.json.bak")));
    }

    [Fact]
    public void HandEditedFile_IsSanitized()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(temp.File("preferences.json"), """
            {
              "SourceCurrency": " usd ",
              "Favorites": ["eur", "EUR", "ZZZ", "USD", null, "jpy"],
              "SelectedFavorite": "GBP",
              "Theme": 42,
              "Compact": null,
              "Onboarding": null,
              "Rating": { "ConversionCount": -4 }
            }
            """);

        var current = Create(temp).Current;

        Assert.Equal("USD", current.SourceCurrency);
        Assert.Equal(["EUR", "JPY"], current.Favorites);
        Assert.Equal("EUR", current.SelectedFavorite);
        Assert.Equal(AppTheme.System, current.Theme);
        Assert.NotNull(current.Compact);
        Assert.NotNull(current.Onboarding);
        Assert.Equal(0, current.Rating.ConversionCount);
    }

    [Fact]
    public void OlderSchema_IsUpgraded()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(temp.File("preferences.json"), """{ "SchemaVersion": 1, "SourceCurrency": "CAD", "Favorites": ["USD"] }""");

        var current = Create(temp).Current;

        Assert.Equal(AppPreferences.CurrentSchemaVersion, current.SchemaVersion);
        Assert.Equal("CAD", current.SourceCurrency);
        Assert.Equal(["USD"], current.Favorites);
    }

    [Fact]
    public void ExternalWrite_IsReloadedWhenFileDateChanges()
    {
        using var temp = new TempDirectory();
        var clock = new ManualTimeProvider(Start);
        var service = Create(temp, clock);
        Assert.Equal("EUR", service.Current.SourceCurrency);
        int changed = 0;
        service.Changed += (_, _) => changed++;

        string path = temp.File("preferences.json");
        File.WriteAllText(path, """{ "SourceCurrency": "CHF", "Favorites": ["EUR"] }""");
        File.SetLastWriteTimeUtc(path, new DateTime(2026, 11, 30, 13, 0, 0, DateTimeKind.Utc));

        // Contrôle limité dans le temps : pas encore relu.
        Assert.Equal("EUR", service.Current.SourceCurrency);

        clock.Advance(PreferencesService.ReloadCheckInterval);
        Assert.Equal("CHF", service.Current.SourceCurrency);
        Assert.Equal(1, changed);

        clock.Advance(PreferencesService.ReloadCheckInterval);
        Assert.Equal("CHF", service.Current.SourceCurrency);
        Assert.Equal(1, changed);
    }

    [Fact]
    public async Task OwnWrite_IsNotReloaded()
    {
        using var temp = new TempDirectory();
        var clock = new ManualTimeProvider(Start);
        var service = Create(temp, clock);
        var prefs = new AppPreferences { SourceCurrency = "SEK" };
        await service.SaveAsync(prefs, TestContext.Current.CancellationToken);

        clock.Advance(PreferencesService.ReloadCheckInterval * 3);

        Assert.Same(prefs, service.Current);
    }

    [Fact]
    public async Task ConcurrentSaves_LeaveValidFile()
    {
        using var temp = new TempDirectory();
        var service = Create(temp);
        string[] codes = ["USD", "GBP", "JPY", "CHF", "CAD", "AUD", "SEK", "NOK"];
        var ct = TestContext.Current.CancellationToken;

        await Task.WhenAll(codes.Select(code => Task.Run(() =>
            service.SaveAsync(new AppPreferences { SourceCurrency = code }, ct), ct)));

        var reloaded = Create(temp).Current;
        Assert.Contains(reloaded.SourceCurrency, codes);
        Assert.Contains(service.Current.SourceCurrency, codes);
    }
}
