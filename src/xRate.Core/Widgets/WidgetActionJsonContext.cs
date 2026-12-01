using System.Text.Json.Serialization;

namespace xRate.Core.Widgets;

/// <summary>Source-generated JSON for the widget action data (AOT: no reflection), case-insensitive.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(WidgetActionData))]
internal partial class WidgetActionJsonContext : JsonSerializerContext
{
}
