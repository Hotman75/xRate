using xRate.Core.Currencies;

namespace xRate.Presentation.Palette.Settings;

/// <summary>
/// One choice of the default-currency lists of the extension settings form (<c>Input.ChoiceSet</c>):
/// <paramref name="Title"/> shown ("USD - US Dollar", "🥇 XAU - Gold"), <paramref name="Code"/> submitted.
/// </summary>
public sealed record SettingsChoice(string Title, CurrencyCode Code)
{
    /// <summary>Value of the choice in the card (the code, "USD").</summary>
    public string Value => Code.Value;
}
