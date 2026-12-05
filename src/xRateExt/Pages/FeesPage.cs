using System;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Presentation.Palette;
using xRateExt.Helpers;
using xRateExt.Hosting;
using xRateExt.Pages.Fees;

namespace xRateExt.Pages;

/// <summary>
/// "Fees" page, one form over the Fees node of preferences.json (targeted edit; a missing file is created from the initial preferences),
/// rebuilt each time the page opens.
/// </summary>
internal sealed partial class FeesPage : ContentPage
{
    private readonly FeesFormContent _form;
    private readonly IPaletteTexts _texts;

    public FeesPage(PaletteHost host)
    {
        _form = new FeesFormContent(host);
        _texts = host.Texts;
        this.Id = ExtensionIdentity.FeesCommandId;
        this.Name = host.Texts.Fees;
        this.Title = host.Texts.Fees;
        this.Icon = new IconInfo("\uE8C7");
        this.AccentColor = BrandAccent.Color;
    }

    public override IContent[] GetContent()
    {
        try
        {
            _form.Reload();
            return [_form];
        }
#pragma warning disable CA1031 // Never let an exception reach the Command Palette host.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return ContentPageFallback.Error(nameof(FeesPage), ex, _texts);
        }
    }
}
