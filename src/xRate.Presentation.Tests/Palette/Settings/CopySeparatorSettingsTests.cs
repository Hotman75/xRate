using xRate.Core.Currencies;
using xRate.Core.Settings;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Settings;
using xRate.Presentation.Tests.Fakes;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette.Settings;

/// <summary>"Decimal separator in copies" list of the extension settings form: choices, submission and toast.</summary>
public class CopySeparatorSettingsTests
{
    private static readonly IPaletteTexts Texts = EnglishPaletteTexts.Instance;

    private static readonly IReadOnlyList<SettingsChoice> PairChoices = SettingsChoices.Build(
        new StubCurrencyCatalog([StubCurrencyCatalog.Info("EUR", "Euro"), StubCurrencyCatalog.Info("USD", "US Dollar")]),
        Eur,
        Usd);

    [Fact]
    public void Choices_AutomaticPeriodComma_ValuesAreTheNames()
    {
        IReadOnlyList<(string Title, string Value)> choices = CopySeparatorSettings.Choices(Texts);

        Assert.Equal(["Automatic", "Period", "Comma"], choices.Select(c => c.Value));
        Assert.Equal(
            [Texts.SettingsCopySeparatorAutomatic, Texts.SettingsCopySeparatorPeriod, Texts.SettingsCopySeparatorComma],
            choices.Select(c => c.Title));
        Assert.All(choices, c => Assert.False(string.IsNullOrWhiteSpace(c.Title)));
    }

    [Theory]
    [InlineData("Comma", CopyDecimalSeparator.Comma)]
    [InlineData("period", CopyDecimalSeparator.Period)]
    [InlineData(" AUTOMATIC ", CopyDecimalSeparator.Automatic)]
    [InlineData("Unknown", CopyDecimalSeparator.Automatic)]
    [InlineData("", CopyDecimalSeparator.Automatic)]
    [InlineData("1", CopyDecimalSeparator.Automatic)]
    public void Submission_ReadsTheSeparatorTolerantly(string value, CopyDecimalSeparator expected)
    {
        SettingsSubmission result = SettingsSubmission.Parse(
            $$"""{"DefaultFrom":"EUR","DefaultTo":"USD","CopyDecimalSeparator":"{{value}}"}""", PairChoices);

        Assert.True(result.IsValid);
        Assert.Equal(expected, result.CopyDecimalSeparator);
    }

    [Fact]
    public void Submission_WithoutTheField_SeparatorNull_PairStillValid()
    {
        SettingsSubmission result = SettingsSubmission.Parse("""{"DefaultFrom":"EUR","DefaultTo":"USD"}""", PairChoices);

        Assert.True(result.IsValid);
        Assert.Null(result.CopyDecimalSeparator);
        Assert.Equal((Eur, Usd), (result.DefaultFrom, result.DefaultTo));
    }

    [Theory]
    [InlineData(CopyDecimalSeparator.Automatic, "Automatic")]
    [InlineData(CopyDecimalSeparator.Period, "Period")]
    [InlineData(CopyDecimalSeparator.Comma, "Comma")]
    public void SeparatorValue_IsTheName(CopyDecimalSeparator separator, string expected)
    {
        Assert.Equal(expected, SettingsSubmission.SeparatorValue(separator));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(SharedCopyFormatEditResult.Saved)]
    [InlineData(SharedCopyFormatEditResult.Unchanged)]
    public void Message_SeparatorSavedOrNotAttempted_PairMessage(SharedCopyFormatEditResult? separator)
    {
        Assert.Equal("Settings saved", CopySeparatorSettings.Message("Settings saved", separator, Texts));
    }

    [Theory]
    [InlineData(SharedCopyFormatEditResult.Unavailable)]
    [InlineData(SharedCopyFormatEditResult.Invalid)]
    public void Message_SeparatorFailed_SaveFailed(SharedCopyFormatEditResult separator)
    {
        Assert.Equal(Texts.SettingsSaveFailed, CopySeparatorSettings.Message("Settings saved", separator, Texts));
    }

    [Theory]
    [InlineData(CopyDecimalSeparator.Automatic, CopyDecimalSeparator.Automatic)]
    [InlineData(CopyDecimalSeparator.Comma, CopyDecimalSeparator.Comma)]
    public void ToSave_Unchanged_NothingToWrite(CopyDecimalSeparator submitted, CopyDecimalSeparator shown)
    {
        Assert.Null(CopySeparatorSettings.ToSave(submitted, shown));
    }

    [Fact]
    public void ToSave_FieldAbsent_NothingToWrite()
    {
        Assert.Null(CopySeparatorSettings.ToSave(null, CopyDecimalSeparator.Comma));
        Assert.Null(CopySeparatorSettings.ToSave(null, null));
    }

    [Theory]
    [InlineData(CopyDecimalSeparator.Comma, CopyDecimalSeparator.Automatic)]
    [InlineData(CopyDecimalSeparator.Automatic, CopyDecimalSeparator.Period)]
    [InlineData(CopyDecimalSeparator.Period, null)]
    public void ToSave_Changed_TheSubmittedValue(CopyDecimalSeparator submitted, CopyDecimalSeparator? shown)
    {
        Assert.Equal(submitted, CopySeparatorSettings.ToSave(submitted, shown));
    }

    [Fact]
    public void UnchangedSeparator_PairSaved_NoSaveFailedToast()
    {
        // Demo or unreadable preferences.json: the separator write would fail, but it is not attempted when unchanged.
        CopyDecimalSeparator? toSave = CopySeparatorSettings.ToSave(CopyDecimalSeparator.Automatic, CopyDecimalSeparator.Automatic);
        SharedCopyFormatEditResult? result = toSave is null ? null : SharedCopyFormatEditResult.Unavailable;

        Assert.Equal("Settings saved", CopySeparatorSettings.Message("Settings saved", result, Texts));
    }

    [Fact]
    public void Message_SeparatorFailed_FavoritesFullKept()
    {
        string full = Texts.FavoritesFull(AppPreferences.MaxFavorites);

        Assert.Equal(full, CopySeparatorSettings.Message(full, SharedCopyFormatEditResult.Unavailable, Texts));
    }
}
