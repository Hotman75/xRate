using xRate.Core.Currencies;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Settings;
using xRate.Presentation.Tests.Fakes;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette.Settings;

/// <summary>Phase 11 V1 : lecture typée du formulaire Settings, jamais d'exception.</summary>
public class SettingsSubmissionTests
{
    private static readonly IReadOnlyList<SettingsChoice> Choices = SettingsChoices.Build(
        new StubCurrencyCatalog(
        [
            StubCurrencyCatalog.Info("EUR", "Euro"),
            StubCurrencyCatalog.Info("USD", "US Dollar"),
            StubCurrencyCatalog.Info("USDT", "Tether", CurrencyKind.Crypto),
        ]),
        Gbp,
        Usd);

    private static SettingsSubmission Parse(string? inputs) => SettingsSubmission.Parse(inputs, Choices);

    [Fact]
    public void Valid_BothCodes()
    {
        SettingsSubmission result = Parse("""{"DefaultFrom":"EUR","DefaultTo":"USDT"}""");

        Assert.True(result.IsValid);
        Assert.Equal(Eur, result.DefaultFrom);
        Assert.Equal(CurrencyCode.Parse("USDT"), result.DefaultTo);
        Assert.Null(result.ErrorMessage(EnglishPaletteTexts.Instance));
    }

    [Fact]
    public void Valid_CurrentValueOutsideCatalog_Accepted()
    {
        Assert.Equal(Gbp, Parse("""{"DefaultFrom":"GBP","DefaultTo":"EUR"}""").DefaultFrom);
    }

    [Fact]
    public void Valid_LowerCaseAndSpaces_Normalized_SameCodeTwiceAccepted()
    {
        SettingsSubmission result = Parse("""{"DefaultFrom":" eur ","DefaultTo":"eur"}""");
        Assert.True(result.IsValid);
        Assert.Equal((Eur, Eur), (result.DefaultFrom, result.DefaultTo));
    }

    [Fact]
    public void Valid_CaseInsensitivePropertyNames_ExtraFieldsIgnored()
    {
        Assert.True(Parse("""{"defaultfrom":"EUR","DEFAULTTO":"USD","Other":1}""").IsValid);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{")]
    [InlineData("not json")]
    [InlineData("[\"EUR\",\"USD\"]")]
    [InlineData("\"EUR\"")]
    [InlineData("null")]
    [InlineData("{\"DefaultFrom\":\"EUR\",}")]
    public void InvalidInput_NoException(string? inputs)
    {
        SettingsSubmission result = Parse(inputs);

        Assert.Equal(SettingsSubmissionStatus.InvalidInput, result.Status);
        Assert.False(result.IsValid);
        Assert.True(result.DefaultFrom.IsEmpty && result.DefaultTo.IsEmpty);
        Assert.Equal("Couldn't save settings", result.ErrorMessage(EnglishPaletteTexts.Instance));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"DefaultFrom":"EUR"}""")]
    [InlineData("""{"DefaultFrom":"","DefaultTo":"USD"}""")]
    [InlineData("""{"DefaultFrom":"EUR","DefaultTo":null}""")]
    [InlineData("""{"DefaultFrom":"EUR","DefaultTo":42}""")]
    [InlineData("""{"DefaultFrom":{"x":1},"DefaultTo":"USD"}""")]
    public void MissingValue(string inputs)
    {
        SettingsSubmission result = Parse(inputs);

        Assert.Equal(SettingsSubmissionStatus.MissingValue, result.Status);
        Assert.Equal("Couldn't save settings", result.ErrorMessage(EnglishPaletteTexts.Instance));
    }

    [Theory]
    [InlineData("""{"DefaultFrom":"E1R","DefaultTo":"USD"}""", "E1R")]
    [InlineData("""{"DefaultFrom":"EUR","DefaultTo":"US"}""", "US")]
    [InlineData("""{"DefaultFrom":"EUR","DefaultTo":"TOOLONG"}""", "TOOLONG")]
    [InlineData("""{"DefaultFrom":"JPY","DefaultTo":"USD"}""", "JPY")]
    public void InvalidCode_ReportsTheValue(string inputs, string value)
    {
        SettingsSubmission result = Parse(inputs);

        Assert.Equal(SettingsSubmissionStatus.InvalidCode, result.Status);
        Assert.Equal(value, result.InvalidValue);
        Assert.Equal($"“{value}” isn't a valid currency code", result.ErrorMessage(EnglishPaletteTexts.Instance));
    }

    [Fact]
    public void InputIds_AreTheV1Names()
    {
        Assert.Equal("DefaultFrom", SettingsSubmission.FromInputId);
        Assert.Equal("DefaultTo", SettingsSubmission.ToInputId);
    }
}
