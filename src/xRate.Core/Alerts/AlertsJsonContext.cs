using System.Text.Json;
using System.Text.Json.Serialization;

namespace xRate.Core.Alerts;

/// <summary>
/// Source-generated serialization of alerts.json (no reflection: PublishTrimmed / AOT).
/// Enums are written as strings ("Above", "Below") so the file stays readable.
/// </summary>
[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(AlertsFile))]
internal partial class AlertsJsonContext : JsonSerializerContext
{
}
