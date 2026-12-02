using System.Globalization;
using xRate.Core.Settings;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Settings;

/// <summary>
/// Phase 7b : une valeur de préréglage de frais inconnue dans preferences.json (version future, édition à la main)
/// ne remet pas tout le fichier aux valeurs par défaut ; elle se lit comme Custom.
/// </summary>
public sealed class FeePresetToleranceTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private string PreferencesPath => _temp.File("preferences.json");

    private PreferencesService Create() =>
        new(PreferencesPath, _temp.File("settings.json"), new ManualTimeProvider(Start), new RegionInfo("FR"));

    private void Write(string preset) => File.WriteAllText(PreferencesPath, $$"""
        {
          "SchemaVersion": 2,
          "SourceCurrency": "GBP",
          "Favorites": ["USD", "JPY"],
          "SelectedFavorite": "JPY",
          "Theme": "Dark",
          "Fees": { "Enabled": true, "Percent": 1.5, "Preset": {{preset}} }
        }
        """);

    [Theory]
    [InlineData("\"Amex\"")]
    [InlineData("\"3\"")]
    [InlineData("\"Visa, Bank\"")]
    [InlineData("42")]
    [InlineData("{ \"name\": \"x\" }")]
    [InlineData("[1]")]
    public void UnknownPreset_ReadsAsCustom_AndKeepsTheFile(string preset)
    {
        Write(preset);

        var current = Create().Current;

        Assert.Equal(FeePreset.Custom, current.Fees.Preset);
        Assert.True(current.Fees.Enabled);
        Assert.Equal(1.5, current.Fees.Percent);
        Assert.Equal("GBP", current.SourceCurrency);
        Assert.Equal(["USD", "JPY"], current.Favorites);
        Assert.Equal(AppTheme.Dark, current.Theme);
        Assert.False(File.Exists(PreferencesPath + ".bak"));
    }

    [Theory]
    [InlineData("\"Visa\"", FeePreset.Visa)]
    [InlineData("\"bank\"", FeePreset.Bank)]
    [InlineData("\"Custom\"", FeePreset.Custom)]
    [InlineData("2", FeePreset.Mastercard)]
    [InlineData("null", FeePreset.None)]
    public void KnownPreset_IsRead(string preset, FeePreset expected)
    {
        Write(preset);
        Assert.Equal(expected, Create().Current.Fees.Preset);
    }

    [Fact]
    public async Task Save_WritesThePresetByName()
    {
        Write("\"Amex\"");
        var service = Create();
        var p = service.Current;
        p.Fees.Preset = FeePreset.Bank;

        await service.SaveAsync(p, TestContext.Current.CancellationToken);

        Assert.Contains("\"Bank\"", await File.ReadAllTextAsync(PreferencesPath, TestContext.Current.CancellationToken), StringComparison.Ordinal);
        Assert.Equal(FeePreset.Bank, Create().Current.Fees.Preset);
    }
}
