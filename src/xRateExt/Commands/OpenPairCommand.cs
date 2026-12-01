using System;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Core.Currencies;
using xRateExt.Helpers;

namespace xRateExt.Commands;

/// <summary>Opens the desktop app on a pair (<c>xrate://pair?base=&amp;quote=</c>), or the Store page if it is missing.</summary>
internal sealed partial class OpenPairCommand : InvokableCommand
{
    private readonly Uri _uri;

    public OpenPairCommand(string name, CurrencyCode baseCode, CurrencyCode quoteCode)
    {
        _uri = new Uri($"xrate://pair?base={Uri.EscapeDataString(baseCode.Value)}&quote={Uri.EscapeDataString(quoteCode.Value)}");
        this.Name = name;
        this.Icon = new IconInfo("\uE8A7");
    }

    public override ICommandResult Invoke()
    {
        AppLauncher.Launch(_uri);
        return CommandResult.Dismiss();
    }
}
