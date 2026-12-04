using System.Text.Json.Serialization;

namespace xRate.Core.Services;

/// <summary>
/// Serialization of settings.json by source generation: compatible with PublishTrimmed
/// (reflection-based serialization is disabled in the Release-published App).
/// </summary>
[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(UserSettings))]
internal partial class SettingsJsonContext : JsonSerializerContext
{
}
