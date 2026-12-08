using System;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Presentation.Palette;
using xRateExt.Helpers;

namespace xRateExt.Commands;

/// <summary>
/// Opens an <c>xrate://</c> link in the desktop app (e.g. "Create alert", <see cref="PaletteDeepLinks.Alert"/>), or
/// announces the app is missing and opens its Store page. Any other scheme is ignored (no-op).
/// </summary>
internal sealed partial class OpenLinkCommand : InvokableCommand
{
    private readonly Uri? _uri;
    private readonly IPaletteTexts _texts;

    public OpenLinkCommand(string name, string link, IPaletteTexts texts)
    {
        _uri = Uri.TryCreate(link, UriKind.Absolute, out Uri? uri) && uri.Scheme == "xrate" ? uri : null;
        _texts = texts;
        this.Name = name;
        this.Icon = new IconInfo("\uE7ED"); // Ringer
        AppPresence.Prime(); // known before the invoke: no wait on the COM thread
    }

    public override ICommandResult Invoke() =>
        _uri is { } uri
            ? SafeInvoke.Run(() => AppLauncher.Open(uri, _texts), _texts, "Open link")
            : CommandResult.KeepOpen();
}
