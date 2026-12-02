using System.Globalization;
using xRate.Core.History;
using xRate.Presentation.Text;
using xRate.Presentation.Text.Resources;

namespace xRate.Presentation.Tests.Text.Resources;

public class ResourceAppTextsTests
{
    private static readonly CultureInfo EnUs = CultureInfo.GetCultureInfo("en-US");

    [Fact]
    public void EnglishResw_RendersExactlyEnglishAppTexts()
    {
        var source = ReswStringSource.FromAppResw("en-US");
        var texts = new ResourceAppTexts(source, culture: () => EnUs);

        var expected = AppTextsExercise.CallAll(EnglishAppTexts.Instance);
        var actual = AppTextsExercise.CallAll(texts);

        Assert.Equal(expected.Count, actual.Count);
        for (int i = 0; i < expected.Count; i++)
        {
            Assert.Equal(expected[i].Member, actual[i].Member);
            Assert.True(expected[i].Value == actual[i].Value,
                $"{expected[i].Member}: expected \"{expected[i].Value}\", got \"{actual[i].Value}\"");
        }
    }

    [Fact]
    public void EnglishResw_HasEveryKeyAskedFor()
    {
        var source = ReswStringSource.FromAppResw("en-US");
        _ = AppTextsExercise.CallAll(new ResourceAppTexts(source, culture: () => EnUs));

        Assert.NotEmpty(source.Requested);
        Assert.Empty(source.Missing);
    }

    [Fact]
    public void EmptySource_FallsBackToEnglishEverywhere()
    {
        var source = new ReswStringSource(new Dictionary<string, string>(), "fr-FR");
        var texts = new ResourceAppTexts(source, culture: () => EnUs);

        Assert.Equal(AppTextsExercise.CallAll(EnglishAppTexts.Instance), AppTextsExercise.CallAll(texts));
    }

    [Fact]
    public void FrenchSource_UsesTemplatesPluralsAndCulture()
    {
        var source = new ReswStringSource(new Dictionary<string, string>
        {
            ["Copied"] = "Copié",
            ["AmountIn"] = "Montant en {0}",
            ["FavoritesCountAccessible_One"] = "{0} favori",
            ["FavoritesCountAccessible_Other"] = "{0} favoris",
            ["RangeShortLabel_Week"] = "1 sem.",
            ["NoRatesBefore"] = "Aucun taux avant le {0}",
            ["SyncJustNow"] = "à l'instant",
        }, "fr-FR");
        var texts = new ResourceAppTexts(source, culture: () => CultureInfo.GetCultureInfo("fr-FR"));

        Assert.Equal("Copié", texts.Copied);
        Assert.Equal("Montant en USD", texts.AmountIn("USD"));
        Assert.Equal("0 favori", texts.FavoritesCountAccessible(0));
        Assert.Equal("1 favori", texts.FavoritesCountAccessible(1));
        Assert.Equal("2 favoris", texts.FavoritesCountAccessible(2));
        Assert.Equal("1 sem.", texts.RangeShortLabel(HistoryRange.Week));
        Assert.Equal("1M", texts.RangeShortLabel(HistoryRange.Month));
        Assert.StartsWith("Aucun taux avant le ", texts.NoRatesBefore, StringComparison.Ordinal);
        Assert.Contains("1999", texts.NoRatesBefore, StringComparison.Ordinal);
        Assert.Equal("à l'instant", texts.Sync.JustNow);
        Assert.Equal("Edit amount", texts.EditAmount);
        Assert.Equal("xRate", texts.TrayToolTip);
    }

    [Fact]
    public void UnknownEnumValue_KeepsFallbackBehavior()
    {
        var texts = new ResourceAppTexts(ReswStringSource.FromAppResw("en-US"), culture: () => EnUs);

        Assert.Throws<ArgumentOutOfRangeException>(() => texts.RangeShortLabel((HistoryRange)99));
        Assert.Equal(EnglishAppTexts.Instance.ModifierKeyName((Core.Settings.HotkeyModifiers)64),
            texts.ModifierKeyName((Core.Settings.HotkeyModifiers)64));
    }

    [Fact]
    public void NullSource_Throws() =>
        Assert.Throws<ArgumentNullException>(() => new ResourceAppTexts(null!));
}
