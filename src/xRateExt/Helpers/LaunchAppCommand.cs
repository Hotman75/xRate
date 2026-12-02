using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace xRateExt.Helpers;

internal sealed partial class LaunchAppCommand : InvokableCommand
{
    public LaunchAppCommand()
    {
        this.Id = ExtensionIdentity.LaunchAppCommandId;
        this.Name = Loc.Get("DesktopApp", "Desktop App");
        this.Icon = new IconInfo("\uE8A7");
    }

    public override ICommandResult Invoke()
    {
        AppLauncher.Launch();
        return CommandResult.Dismiss();
    }
}
