using System;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Presentation.Palette;

namespace xRateExt.Commands;

/// <summary>
/// Invokable command built on first invoke (its construction would read files, e.g. the rates service): an empty
/// state action stays free until used. A page as target is not supported (invoke only).
/// </summary>
internal sealed partial class DeferredCommand : InvokableCommand
{
    private readonly Lazy<ICommand> _command;
    private readonly IPaletteTexts _texts;

    public DeferredCommand(string name, Func<ICommand> command, IPaletteTexts texts)
    {
        _command = new Lazy<ICommand>(command);
        _texts = texts;
        this.Name = name;
    }

    public override ICommandResult Invoke() =>
        SafeInvoke.Run(
            () => _command.Value is IInvokableCommand invokable ? invokable.Invoke(this) : CommandResult.KeepOpen(),
            _texts,
            "Deferred command");
}
