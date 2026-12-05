using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRateExt.Helpers;
using xRateExt.Hosting;
using xRateExt.Pages.Settings;

namespace xRateExt.Pages;

/// <summary>"Settings" page (settings.json v1): one form, rebuilt each time the page opens.</summary>
internal sealed partial class SettingsPage : ContentPage
{
    private readonly SettingsFormContent _form;

    public SettingsPage(PaletteHost host)
    {
        _form = new SettingsFormContent(host);
        this.Id = ExtensionIdentity.SettingsCommandId;
        this.Name = host.Texts.Settings;
        this.Icon = new IconInfo("");
        this.AccentColor = BrandAccent.Color;
    }

    public override IContent[] GetContent()
    {
        _form.Reload();
        return [_form];
    }
}
