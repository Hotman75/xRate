using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Presentation.Palette;
using xRateExt.Commands;
using xRateExt.Text;

namespace xRateExt.Helpers;

/// <summary>"Desktop App": opens xRate, or announces it is missing and opens its Store page (phase 11, V7).</summary>
internal sealed partial class LaunchAppCommand : InvokableCommand
{
    private readonly IPaletteTexts _texts;

    public LaunchAppCommand()
        : this(null)
    {
    }

    /// <param name="texts">Texts of the toasts; null: the extension resources.</param>
    public LaunchAppCommand(IPaletteTexts? texts)
    {
        _texts = texts ?? ResourcePaletteTexts.Instance;
        this.Id = ExtensionIdentity.LaunchAppCommandId;
        this.Name = Loc.Get("DesktopApp", "Desktop App");
        this.Icon = new IconInfo("");
        AppPresence.Prime(); // known before the invoke: no wait on the COM thread
    }

    public override ICommandResult Invoke() =>
        SafeInvoke.Run(() => AppLauncher.Open(AppLauncher.AppUri, _texts), _texts, "Launch app");
}
