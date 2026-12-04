using System.Text.Json.Serialization;

namespace xRate.Core.Settings;

/// <summary>
/// Serialization of preferences.json by source generation (AOT / PublishTrimmed):
/// indented JSON, enums written as strings.
/// </summary>
[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(AppPreferences))]
internal partial class PreferencesJsonContext : JsonSerializerContext
{
}
