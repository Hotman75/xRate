using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using System.Linq;
using System.Text.Json;
using xRateExt.Helpers;
using xRateExt.Json;
using xRate.Core.Helpers;
using xRate.Core.Services;

namespace xRateExt.Pages;

internal sealed partial class SettingsFormContent : FormContent
{
    private readonly SettingsService _settingsService = new();

    public SettingsFormContent()
    {
        Reload();
    }

    public void Reload()
    {
        var settings = _settingsService.GetSettings(true);

        var choicesJson = string.Join(",", CurrencyMapper.SupportedCurrencies.Select(item =>
        {
            string displayTitle = $"{item.IsoCode} - {item.Name}";

            if (item.IsEmoji) displayTitle = $"{item.Emoji} {displayTitle}";

            return $"{{\"title\":\"{JsonEncodedText.Encode(displayTitle)}\",\"value\":\"{item.IsoCode}\"}}";
        }));

        TemplateJson = $$"""
        {
            "type": "AdaptiveCard",
            "$schema": "http://adaptivecards.io/schemas/adaptive-card.json",
            "version": "1.5",
            "body": [
                {
                    "type": "TextBlock",
                    "text": "{{T("Settings", "Settings")}}",
                    "size": "Large",
                    "weight": "Bolder"
                },
                {
                    "type": "TextBlock",
                    "text": "{{T("SettingsDefaultFrom", "Default 'From' Currency")}}",
                    "wrap": true
                },
                {
                    "type": "Input.ChoiceSet",
                    "id": "DefaultFrom",
                    "value": "{{settings.DefaultFrom}}",
                    "choices": [{{choicesJson}}]
                },
                {
                    "type": "TextBlock",
                    "text": "{{T("SettingsDefaultTo", "Default 'To' Currency")}}",
                    "wrap": true
                },
                {
                    "type": "Input.ChoiceSet",
                    "id": "DefaultTo",
                    "value": "{{settings.DefaultTo}}",
                    "choices": [{{choicesJson}}]
                }
            ],
            "actions": [
                {
                    "type": "Action.Submit",
                    "title": "{{T("SaveSettings", "Save Settings")}}",
                    "style": "positive"
                }
            ]
        }
        """;
    }

    /// <summary>Localized text (v1 English text when the key is missing), JSON-escaped for the card template.</summary>
    private static string T(string key, string v1Text) => JsonEncodedText.Encode(Loc.Get(key, v1Text)).ToString();

    public override ICommandResult SubmitForm(string inputs, string data)
    {
        var formInput = JsonSerializer.Deserialize(inputs, ExtensionJsonContext.Default.SettingsFormInputs);
        if (formInput != null)
        {
            var from = formInput.DefaultFrom;
            var to = formInput.DefaultTo;

            if (!string.IsNullOrEmpty(from) && !string.IsNullOrEmpty(to))
            {
                var currentSettings = _settingsService.GetSettings();
                currentSettings.DefaultFrom = from;
                currentSettings.DefaultTo = to;

                _ = _settingsService.SaveSettingsAsync(currentSettings);
            }
        }

        return CommandResult.GoHome();
    }
}

internal sealed partial class SettingsPage : ContentPage
{
    private readonly SettingsFormContent _form = new();

    public SettingsPage()
    {
        this.Id = ExtensionIdentity.SettingsCommandId;
        this.Name = Loc.Get("Settings", "Settings");
        this.Icon = new IconInfo("\uE713");
    }

    public override IContent[] GetContent()
    {
        _form.Reload();
        return [_form];
    }
}