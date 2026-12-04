using System.Collections.Generic;
using System.Text.Json.Nodes;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Fees;

namespace xRateExt.Pages.Fees;

/// <summary>
/// Adaptive Card 1.5 of the Fees form (Lot E, E9): title, preset list (<see cref="FeeSubmission.PresetInputId"/>),
/// custom percentage (<see cref="FeeSubmission.CustomPercentInputId"/>, used with the Custom preset), "Save fee" button.
/// Built with <see cref="JsonObject"/> (escaping handled by the serializer, no reflection, AOT-compatible).
/// </summary>
internal static class FeesCardBuilder
{
    /// <summary>Bounds of the custom percentage (same as the app and the Core editor).</summary>
    private const int MinPercent = -25;
    private const int MaxPercent = 25;

    /// <summary>
    /// JSON template of the card. <paramref name="customPercent"/>: value of the <c>Input.Number</c>, written as a JSON
    /// number (Adaptive Cards schema); null omits the key (empty field).
    /// </summary>
    public static string Build(IPaletteTexts texts, IReadOnlyList<FeeChoice> choices, string selected, double? customPercent)
    {
        var body = new JsonArray();
        body.Add((JsonNode)new JsonObject
        {
            ["type"] = "TextBlock",
            ["text"] = texts.Fees,
            ["size"] = "Large",
            ["weight"] = "Bolder",
        });
        body.Add((JsonNode)Label(texts.FeePreset));
        body.Add((JsonNode)ChoiceSet(FeeSubmission.PresetInputId, selected, choices));
        body.Add((JsonNode)Label(texts.FeeCustomPercent));
        var percentInput = new JsonObject
        {
            ["type"] = "Input.Number",
            ["id"] = FeeSubmission.CustomPercentInputId,
            ["min"] = MinPercent,
            ["max"] = MaxPercent,
        };
        if (customPercent is { } percent && double.IsFinite(percent)) percentInput["value"] = JsonValue.Create(percent);
        body.Add((JsonNode)percentInput);

        var actions = new JsonArray();
        actions.Add((JsonNode)new JsonObject
        {
            ["type"] = "Action.Submit",
            ["title"] = texts.SaveFee,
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

    private static JsonObject ChoiceSet(string id, string value, IReadOnlyList<FeeChoice> choices)
    {
        var items = new JsonArray();
        foreach (FeeChoice choice in choices)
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
