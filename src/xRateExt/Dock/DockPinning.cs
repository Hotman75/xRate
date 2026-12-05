using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Dock;

namespace xRateExt.Dock;

/// <summary>
/// Makes a favorite row pinnable: its main command gets the stable id of its pair (<see cref="DockPairIds"/>), which
/// the Command Palette stores and resolves again through <c>GetCommandItem</c> (unit rate and change, no amount).
/// </summary>
internal static class DockPinning
{
    /// <summary><paramref name="item"/> with the pair id on its command when <paramref name="row"/> is a favorite pair row.</summary>
    public static ListItem Apply(ListItem item, PaletteRow row)
    {
        if (row.Kind == PaletteRowKind.Favorite && row.Details is { } seed && seed.From != seed.To && item.Command is Command command)
        {
            command.Id = DockPairIds.Of(seed.From, seed.To);
        }
        return item;
    }
}
