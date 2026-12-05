using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRateExt.Hosting;

namespace xRateExt;

/// <summary>
/// Commands of the extension: "xRate" (v1 command, unchanged), "xRate favorites", "Convert clipboard" and the conversion
/// fallback shown in the Command Palette root results. Building it reads no file (Core services are lazy).
/// </summary>
public partial class xRateExtCommandsProvider : CommandProvider
{
    public const string ProviderId = ExtensionIdentity.ProviderId;
    private readonly ICommandItem[] _commands;
    private readonly IFallbackCommandItem[] _fallbacks;

    public xRateExtCommandsProvider()
    {
        Id = ProviderId;
        DisplayName = "xRate";

        var icon = IconHelpers.FromRelativePath("Assets\\icon.png");
        var composition = new PaletteComposition();

        _commands = [
            new ListItem(composition.Main)
            {
                Title = "xRate",
                Subtitle = composition.Host.Texts.MainCommandSubtitle,
                Icon = icon
            },
            new ListItem(composition.Favorites)
            {
                Title = composition.Host.Texts.FavoritesTopLevelTitle,
                Subtitle = composition.Host.Texts.FavoritesCommandSubtitle,
                Icon = icon
            },
            // Stable Id (ClipboardCommandId): the same command in the home links, the Dock and an Alt+number binding.
            new ListItem(composition.Clipboard)
            {
                Title = composition.Host.Texts.ConvertClipboard,
                Subtitle = "xRate",
                Icon = composition.Clipboard.Icon
            }
        ];

        // The 2nd and 3rd targets of "100 usd to eur, gbp, jpy" get their own items (hidden when absent).
        _fallbacks = [composition.Fallback, composition.FallbackSecondTarget, composition.FallbackThirdTarget];
    }

    public override ICommandItem[] TopLevelCommands() => _commands;

    public override IFallbackCommandItem[] FallbackCommands() => _fallbacks;
}
