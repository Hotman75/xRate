using xRate.Core.Settings;

namespace xRate.Presentation.Palette.Fees;

/// <summary>
/// One choice of the preset list of the extension fee form (Lot E, E9; <c>Input.ChoiceSet</c>):
/// <paramref name="Title"/> shown ("Visa (0.4%)"), <paramref name="Preset"/> submitted by name.
/// </summary>
public sealed record FeeChoice(string Title, FeePreset Preset)
{
    /// <summary>Value of the choice in the card (the preset name, "Visa"), as preferences.json stores it.</summary>
    public string Value => Preset.ToString();
}
