using System.Text.Json.Serialization;

namespace xRate.Core.History;

/// <summary>
/// Source-generated JSON for history/*.json: compatible with PublishTrimmed and AOT (no reflection).
/// </summary>
[JsonSourceGenerationOptions(WriteIndented = false)]
[JsonSerializable(typeof(HistoryFile))]
internal partial class HistoryJsonContext : JsonSerializerContext
{
}
