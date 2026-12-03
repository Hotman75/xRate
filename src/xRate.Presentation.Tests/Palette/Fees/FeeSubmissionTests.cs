using xRate.Core.Settings;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Fees;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette.Fees;

/// <summary>Lot E (E9) : formulaire des frais de l'extension.</summary>
public class FeeSubmissionTests
{
    [Theory]
    [InlineData("""{"Preset":"Visa"}""", FeePreset.Visa, 0)]
    [InlineData("""{"Preset":"none","CustomPercent":"9"}""", FeePreset.None, 0)]
    [InlineData("""{"Preset":"Custom","CustomPercent":"1.5"}""", FeePreset.Custom, 1.5)]
    [InlineData("""{"Preset":"Custom","CustomPercent":"-2,25 %"}""", FeePreset.Custom, -2.25)]
    [InlineData("""{"preset":"Custom","customPercent":3}""", FeePreset.Custom, 3)]
    public void Parse_Valid(string inputs, FeePreset preset, double percent)
    {
        FeeSubmission submission = FeeSubmission.Parse(inputs);
        Assert.True(submission.IsValid);
        Assert.Equal(preset, submission.Preset);
        Assert.Equal(percent, submission.CustomPercent);
        Assert.Null(submission.ErrorMessage(EnglishPaletteTexts.Instance, En));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{oops")]
    [InlineData("""{"Preset":"Amex"}""")]
    [InlineData("""{"Preset":"2"}""")]
    [InlineData("""{"Preset":42}""")]
    public void Parse_InvalidInput(string? inputs)
    {
        FeeSubmission submission = FeeSubmission.Parse(inputs);
        Assert.Equal(FeeSubmissionStatus.InvalidInput, submission.Status);
        Assert.Equal("Couldn't save the fee", submission.ErrorMessage(EnglishPaletteTexts.Instance, En));
    }

    [Theory]
    [InlineData("""{"Preset":"Custom"}""")]
    [InlineData("""{"Preset":"Custom","CustomPercent":""}""")]
    [InlineData("""{"Preset":"Custom","CustomPercent":"abc"}""")]
    [InlineData("""{"Preset":"Custom","CustomPercent":"25.01"}""")]
    [InlineData("""{"Preset":"Custom","CustomPercent":"-30"}""")]
    [InlineData("""{"Preset":"Custom","CustomPercent":"NaN"}""")]
    public void Parse_InvalidPercent(string inputs)
    {
        FeeSubmission submission = FeeSubmission.Parse(inputs);
        Assert.Equal(FeeSubmissionStatus.InvalidPercent, submission.Status);
        Assert.Equal("Enter a fee between -25% and 25%", submission.ErrorMessage(EnglishPaletteTexts.Instance, En));
    }

    [Fact]
    public void Choices_EveryPreset_WithPercent()
    {
        IReadOnlyList<FeeChoice> choices = FeeChoices.Build(EnglishPaletteTexts.Instance, En);
        Assert.Equal(Enum.GetValues<FeePreset>(), choices.Select(c => c.Preset));
        Assert.Equal(["None", "Visa (0.4%)", "Mastercard (0.3%)", "Bank (2.5%)", "Custom"], choices.Select(c => c.Title));
        Assert.Equal(["None", "Visa", "Mastercard", "Bank", "Custom"], choices.Select(c => c.Value));
    }

    [Fact]
    public void Selected_AndPrefill()
    {
        Assert.Equal(FeePreset.None, FeeChoices.Selected(null));
        Assert.Equal(FeePreset.None, FeeChoices.Selected(new FeePreferences { Enabled = false, Preset = FeePreset.Bank }));
        Assert.Equal(FeePreset.Bank, FeeChoices.Selected(new FeePreferences { Enabled = true, Preset = FeePreset.Bank, Percent = 2.5 }));

        var custom = new FeePreferences { Enabled = true, Preset = FeePreset.Custom, Percent = 1.75 };
        Assert.Equal("1.75", FeeChoices.CustomPercentText(custom));
        Assert.Equal(string.Empty, FeeChoices.CustomPercentText(new FeePreferences { Enabled = true, Preset = FeePreset.Visa, Percent = 0.4 }));
    }

    [Fact]
    public void CustomPercentValue_IsANumber_OnlyForACustomFee()
    {
        Assert.Equal(1.75, FeeChoices.CustomPercentValue(new FeePreferences { Enabled = true, Preset = FeePreset.Custom, Percent = 1.75 }));
        Assert.Equal(-1.24, FeeChoices.CustomPercentValue(new FeePreferences { Enabled = true, Preset = FeePreset.Custom, Percent = -1.2401 }));

        Assert.Null(FeeChoices.CustomPercentValue(null));
        Assert.Null(FeeChoices.CustomPercentValue(new FeePreferences { Enabled = false, Preset = FeePreset.Custom, Percent = 1.5 }));
        Assert.Null(FeeChoices.CustomPercentValue(new FeePreferences { Enabled = true, Preset = FeePreset.Visa, Percent = 0.4 }));
        Assert.Null(FeeChoices.CustomPercentValue(new FeePreferences { Enabled = true, Preset = FeePreset.Custom, Percent = double.NaN }));
    }
}
