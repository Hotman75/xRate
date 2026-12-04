using xRate.Core.Settings;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Settings;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette.Settings;

/// <summary>Saving the default pair from the extension settings form: what is written and the toast.</summary>
public class DefaultPairSaveRulesTests
{
    private static readonly IPaletteTexts Texts = EnglishPaletteTexts.Instance;

    private static readonly ResolvedDefaultPair EurUsd = new(Eur, Usd, DefaultPairOrigin.Preferences);
    private static readonly ResolvedDefaultPair GbpJpy = new(Gbp, Jpy, DefaultPairOrigin.LegacySettings);

    [Theory]
    [InlineData(null, true)]
    [InlineData(SharedFavoriteEditResult.DefaultPairSet, true)]
    [InlineData(SharedFavoriteEditResult.Unavailable, true)]
    [InlineData(SharedFavoriteEditResult.LimitReached, false)]
    public void WritesSettings_UnlessFavoritesFull(SharedFavoriteEditResult? preferences, bool expected)
    {
        Assert.Equal(expected, DefaultPairSaveRules.WritesSettings(preferences));
    }

    [Fact]
    public void PreferencesSet_PairResolved_Saved()
    {
        Assert.Equal(Texts.SettingsSaved,
            DefaultPairSaveRules.Message(SharedFavoriteEditResult.DefaultPairSet, settingsSaved: true, Eur, Usd, EurUsd, Texts));
        Assert.Equal(Texts.SettingsSaved,
            DefaultPairSaveRules.Message(SharedFavoriteEditResult.DefaultPairSet, settingsSaved: false, Eur, Usd, EurUsd, Texts));
    }

    [Fact]
    public void NoPreferences_SettingsJsonSaved_PairResolved_Saved()
    {
        var resolved = new ResolvedDefaultPair(Gbp, Jpy, DefaultPairOrigin.LegacySettings);

        Assert.Equal(Texts.SettingsSaved, DefaultPairSaveRules.Message(null, settingsSaved: true, Gbp, Jpy, resolved, Texts));
    }

    [Fact]
    public void NothingWritten_Failed()
    {
        Assert.Equal(Texts.SettingsSaveFailed, DefaultPairSaveRules.Message(null, settingsSaved: false, Eur, Usd, EurUsd, Texts));
        Assert.Equal(Texts.SettingsSaveFailed,
            DefaultPairSaveRules.Message(SharedFavoriteEditResult.Unavailable, settingsSaved: false, Eur, Usd, EurUsd, Texts));
    }

    [Fact]
    public void Written_ButAnotherPairResolved_Failed()
    {
        // settings.json saved, but a valid preferences.json the editor could not update still decides the pair.
        Assert.Equal(Texts.SettingsSaveFailed,
            DefaultPairSaveRules.Message(SharedFavoriteEditResult.Unavailable, settingsSaved: true, Eur, Usd, GbpJpy, Texts));
    }

    [Fact]
    public void FavoritesFull_ExplainsTheLimit()
    {
        Assert.Equal(Texts.FavoritesFull(AppPreferences.MaxFavorites),
            DefaultPairSaveRules.Message(SharedFavoriteEditResult.LimitReached, settingsSaved: false, Eur, Usd, GbpJpy, Texts));
    }

    [Fact]
    public void SameCodeTwice_SavedWhenItsSourceIsUsed()
    {
        Assert.Equal(Texts.SettingsSaved, DefaultPairSaveRules.Message(null, settingsSaved: true, Eur, Eur, EurUsd, Texts));
    }

    [Fact]
    public void SameCodeTwice_AnotherSourceUsed_Failed()
    {
        // Written, but the pair actually used does not start with the chosen code.
        Assert.Equal(Texts.SettingsSaveFailed, DefaultPairSaveRules.Message(null, settingsSaved: true, Jpy, Jpy, EurUsd, Texts));
    }
}
