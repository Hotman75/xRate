using System;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Core.Currencies;
using xRate.Presentation.Palette;
using xRateExt.Helpers;
using xRateExt.Text;

namespace xRateExt.Commands;

/// <summary>
/// Opens the desktop app on a pair (<c>xrate://pair?base=&amp;quote=</c>), or announces it is missing and opens its Store
/// page (phase 11, V7: palette dismissed only when the app is launched).
/// </summary>
internal sealed partial class OpenPairCommand : InvokableCommand
{
    private readonly Uri _uri;
    private readonly IPaletteTexts _texts;

    /// <param name="texts">Texts of the toasts; null: the extension resources.</param>
    public OpenPairCommand(string name, CurrencyCode baseCode, CurrencyCode quoteCode, IPaletteTexts? texts = null)
    {
        _uri = new Uri($"xrate://pair?base={Uri.EscapeDataString(baseCode.Value)}&quote={Uri.EscapeDataString(quoteCode.Value)}");
        _texts = texts ?? ResourcePaletteTexts.Instance;
        this.Name = name;
        this.Icon = new IconInfo("");
        AppPresence.Prime(); // known before the invoke: no wait on the COM thread
    }

    public override ICommandResult Invoke() =>
        SafeInvoke.Run(() => AppLauncher.Open(_uri, _texts), _texts, "Open pair");
}
