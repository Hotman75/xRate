using System.Text.Json;
using System.Text.Json.Serialization;

namespace xRate.Core.Conversions;

/// <summary>
/// Source-generated serialization of conversions.json (no reflection: PublishTrimmed / AOT).
/// Enums written as strings ("Board", "Clipboard"); not indented (up to 200 entries).
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(ConversionHistoryFile))]
internal partial class ConversionHistoryJsonContext : JsonSerializerContext
{
}
