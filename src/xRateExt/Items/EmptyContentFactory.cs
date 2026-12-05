using System;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Presentation.Palette;
using xRateExt.Commands;

namespace xRateExt.Items;

/// <summary>
/// <c>EmptyContent</c> of a page from an empty state row (<see cref="PaletteEmptyStates"/>): sentence, hint and the
/// action. Built in the page constructor with a command that needs no Core service, so no file is read.
/// </summary>
internal static class EmptyContentFactory
{
    private const string InfoGlyph = "\uE946";

    /// <summary>Item of <paramref name="row"/> whose Enter runs <paramref name="command"/> (named after the row action).</summary>
    public static CommandItem Create(PaletteRow row, ICommand command)
    {
        ArgumentNullException.ThrowIfNull(row);
        return new CommandItem(command)
        {
            Title = row.Title,
            Subtitle = row.Subtitle,
            Icon = new IconInfo(InfoGlyph),
        };
    }

    /// <summary>Same as <see cref="Create(PaletteRow, ICommand)"/>; the command is built on first Enter only.</summary>
    public static CommandItem Create(PaletteRow row, Func<ICommand> command, IPaletteTexts texts)
    {
        ArgumentNullException.ThrowIfNull(row);
        return Create(row, new DeferredCommand(row.Primary.Name, command, texts));
    }
}
