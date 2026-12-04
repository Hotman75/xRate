using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRateExt.Hosting;

namespace xRateExt;

/// <summary>
/// Commands of the extension: "xRate" (v1 command, unchanged), "xRate favorites" (phase 7) and the conversion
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
                Subtitle = composition.Host.Texts.MainCommandSubtitle, // phase 11 V13
                Icon = icon
            },
            new ListItem(composition.Favorites)
            {
                Title = composition.Host.Texts.FavoritesTopLevelTitle,
                Subtitle = composition.Host.Texts.FavoritesCommandSubtitle,
                Icon = icon
            }
        ];

        _fallbacks = [composition.Fallback];
    }

    public override ICommandItem[] TopLevelCommands() => _commands;

    public override IFallbackCommandItem[] FallbackCommands() => _fallbacks;
}
