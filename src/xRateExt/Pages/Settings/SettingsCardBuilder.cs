using System.Collections.Generic;
using System.Text.Json.Nodes;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Settings;

namespace xRateExt.Pages.Settings;

/// <summary>
/// Adaptive Card 1.5 of the Settings form (v1 layout kept: title, "Default 'From' Currency" list, "Default 'To' Currency"
/// list, "Save Settings" button; ids <see cref="SettingsSubmission.FromInputId"/> / <see cref="SettingsSubmission.ToInputId"/>).
/// Built with <see cref="JsonObject"/> (escaping handled by the serializer, no reflection, AOT-compatible).
/// </summary>
internal static class SettingsCardBuilder
{
    /// <summary>JSON template of the card, with <paramref name="choices"/> in both lists.</summary>
    public static string Build(IPaletteTexts texts, IReadOnlyList<SettingsChoice> choices, string defaultFrom, string defaultTo)
    {
        var body = new JsonArray();
        body.Add((JsonNode)new JsonObject
        {
            ["type"] = "TextBlock",
            ["text"] = texts.Settings,
            ["size"] = "Large",
            ["weight"] = "Bolder",
        });
        body.Add((JsonNode)Label(texts.SettingsDefaultFrom));
        body.Add((JsonNode)ChoiceSet(SettingsSubmission.FromInputId, defaultFrom, choices));
        body.Add((JsonNode)Label(texts.SettingsDefaultTo));
        body.Add((JsonNode)ChoiceSet(SettingsSubmission.ToInputId, defaultTo, choices));

        var actions = new JsonArray();
        actions.Add((JsonNode)new JsonObject
        {
            ["type"] = "Action.Submit",
            ["title"] = texts.SaveSettings,
            ["style"] = "positive",
        });

        var card = new JsonObject
        {
            ["type"] = "AdaptiveCard",
            ["$schema"] = "http://adaptivecards.io/schemas/adaptive-card.json",
            ["version"] = "1.5",
            ["body"] = body,
            ["actions"] = actions,
        };
        return card.ToJsonString();
    }

    private static JsonObject Label(string text) => new()
    {
        ["type"] = "TextBlock",
        ["text"] = text,
        ["wrap"] = true,
    };

    private static JsonObject ChoiceSet(string id, string value, IReadOnlyList<SettingsChoice> choices)
    {
        var items = new JsonArray();
        foreach (SettingsChoice choice in choices)
        {
            items.Add((JsonNode)new JsonObject
            {
                ["title"] = choice.Title,
                ["value"] = choice.Value,
            });
        }

        return new JsonObject
        {
            ["type"] = "Input.ChoiceSet",
            ["id"] = id,
            ["value"] = value,
            ["choices"] = items,
        };
    }
}
