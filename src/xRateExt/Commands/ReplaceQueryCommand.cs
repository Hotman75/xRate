using System;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Presentation.Palette;

namespace xRateExt.Commands;

/// <summary>Lot E (E4): replaces the search text of the page ("Swap currencies"); the palette stays open on the new query.</summary>
internal sealed partial class ReplaceQueryCommand : InvokableCommand
{
    private readonly string _query;
    private readonly Action<string> _replace;
    private readonly IPaletteTexts _texts;

    public ReplaceQueryCommand(string name, string query, Action<string> replace, IPaletteTexts texts)
    {
        _query = query;
        _replace = replace;
        _texts = texts;
        this.Name = name;
        this.Icon = new IconInfo("\uE8AB");
    }

    public override ICommandResult Invoke() => SafeInvoke.Run(
        () =>
        {
            _replace(_query);
            return CommandResult.KeepOpen();
        },
        _texts,
        "Swap currencies");
}
