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
    private readonly PaletteComposition _composition;
    private readonly ICommandItem _clipboardItem;

    public xRateExtCommandsProvider()
    {
        Id = ProviderId;
        DisplayName = "xRate";

        var icon = IconHelpers.FromRelativePath("Assets\\icon.png");
        var composition = new PaletteComposition();
        _composition = composition;
        _clipboardItem = new ListItem(composition.Clipboard)
        {
            Title = composition.Host.Texts.ConvertClipboard,
            Subtitle = "xRate",
            Icon = composition.Clipboard.Icon
        };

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
                Icon = composition.Favorites.Icon // distinct icon per top-level command (star, as the page)
            },
            // Stable Id (ClipboardCommandId): the same command in the home links, the Dock and an Alt+number binding.
            _clipboardItem
        ];

        // The 2nd and 3rd targets of "100 usd to eur, gbp, jpy" get their own items (hidden when absent).
        _fallbacks = [composition.Fallback, composition.FallbackSecondTarget, composition.FallbackThirdTarget];
    }

    public override ICommandItem[] TopLevelCommands() => _commands;

    public override IFallbackCommandItem[] FallbackCommands() => _fallbacks;

    /// <summary>Dock bands (PowerToys 0.97+; an older host never asks): the favorites ticker.</summary>
    public override ICommandItem[] GetDockBands()
    {
        try
        {
            return [_composition.Dock.Band];
        }
#pragma warning disable CA1031 // Never let an exception reach the Command Palette host.
        catch (System.Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Dock bands failed: {ex.Message}");
            return [];
        }
    }

    /// <summary>
    /// Item of a stable id (pinned to the Dock, bound to a key): a pair ("com.hotman.xrate.pair.EUR-USD", unit rate and
    /// change), "Convert clipboard", otherwise the Toolkit lookup of the top-level commands.
    /// </summary>
    public override ICommandItem? GetCommandItem(string id)
    {
        try
        {
            if (id == ExtensionIdentity.ClipboardCommandId) return _clipboardItem;
            return _composition.Dock.PinnedPair(id) ?? base.GetCommandItem(id);
        }
#pragma warning disable CA1031 // Never let an exception reach the Command Palette host.
        catch (System.Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Command item {id} failed: {ex.Message}");
            return null;
        }
    }

    /// <summary>Command of a stable id: a pinned pair opens it in the app; otherwise the Toolkit lookup.</summary>
    public override ICommand? GetCommand(string id)
    {
        try
        {
            if (id == ExtensionIdentity.ClipboardCommandId) return _composition.Clipboard;
            return _composition.Dock.PairCommand(id) ?? base.GetCommand(id);
        }
#pragma warning disable CA1031 // Never let an exception reach the Command Palette host.
        catch (System.Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Command {id} failed: {ex.Message}");
            return null;
        }
    }
}
