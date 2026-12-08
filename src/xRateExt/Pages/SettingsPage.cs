using System;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Presentation.Palette;
using xRateExt.Helpers;
using xRateExt.Hosting;
using xRateExt.Pages.Settings;

namespace xRateExt.Pages;

/// <summary>"Settings" page (settings.json v1): one form, rebuilt each time the page opens.</summary>
internal sealed partial class SettingsPage : ContentPage
{
    private readonly SettingsFormContent _form;
    private readonly IPaletteTexts _texts;

    public SettingsPage(PaletteHost host)
    {
        _form = new SettingsFormContent(host);
        _texts = host.Texts;
        this.Id = ExtensionIdentity.SettingsCommandId;
        this.Name = host.Texts.Settings;
        this.Icon = new IconInfo("");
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
            return ContentPageFallback.Error(nameof(SettingsPage), ex, _texts);
        }
    }
}
