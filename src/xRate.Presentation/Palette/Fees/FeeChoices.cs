using System.Globalization;
using xRate.Core.Rates.Adjustments;
using xRate.Core.Settings;

namespace xRate.Presentation.Palette.Fees;

/// <summary>
/// Preset list of the extension fee form (Lot E, E9), in the order of the app's fee panel: None, Visa (0.4%),
/// Mastercard (0.3%), Bank (2.5%), Custom. Every <see cref="FeePreset"/> value is listed (<see cref="Enum.GetValues{TEnum}"/>,
/// no exhaustive switch), so a new preset appears without change here. Pure.
/// </summary>
public static class FeeChoices
{
    /// <summary>Choices of the form; fixed presets show their percentage.</summary>
    public static IReadOnlyList<FeeChoice> Build(IPaletteTexts texts, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(texts);
        var choices = new List<FeeChoice>();
        foreach (FeePreset preset in Enum.GetValues<FeePreset>())
        {
            choices.Add(new FeeChoice(TitleOf(preset, texts, culture), preset));
        }
        return choices;
    }

    /// <summary>"None", "Visa (0.4%)", "Bank (2.5%)", "Custom".</summary>
    public static string TitleOf(FeePreset preset, IPaletteTexts texts, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(texts);
        string name = preset switch
        {
            FeePreset.None => texts.FeePresetNone,
            FeePreset.Bank => texts.FeePresetBank,
            FeePreset.Custom => texts.FeePresetCustom,
            _ => preset.ToString(), // brand names (Visa, Mastercard) are not translated
        };
        return FeePresets.PercentOf(preset) is { } percent
            ? texts.FeePresetOption(name, PaletteAdjustments.FormatPercent(percent, culture))
            : name;
    }

    /// <summary>Preset to select for the saved <paramref name="fees"/>: None when disabled or absent.</summary>
    public static FeePreset Selected(FeePreferences? fees)
    {
        if (fees is null || !fees.Enabled) return FeePreset.None;
        return Enum.IsDefined(fees.Preset) ? fees.Preset : FeePreset.Custom;
    }

    /// <summary>Custom percent to prefill: the saved percent when the fee is custom, empty otherwise.</summary>
    public static string CustomPercentText(FeePreferences? fees)
    {
        if (fees is null || !fees.Enabled || Selected(fees) != FeePreset.Custom || !double.IsFinite(fees.Percent)) return string.Empty;
        return fees.Percent.ToString("0.##", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Custom percent to prefill as a number (value of the card's <c>Input.Number</c>, a JSON number): the saved percent
    /// rounded like <see cref="CustomPercentText"/> (2 decimals) when the fee is custom, null otherwise (value omitted).
    /// </summary>
    public static double? CustomPercentValue(FeePreferences? fees)
    {
        if (fees is null || !fees.Enabled || Selected(fees) != FeePreset.Custom || !double.IsFinite(fees.Percent)) return null;
        return Math.Round(fees.Percent, 2, MidpointRounding.AwayFromZero);
    }
}
