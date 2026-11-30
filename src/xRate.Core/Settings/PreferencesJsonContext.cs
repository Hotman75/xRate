using System.Text.Json.Serialization;

namespace xRate.Core.Settings;

/// <summary>
/// Sérialisation de preferences.json par génération de source (AOT / PublishTrimmed) :
/// JSON indenté, enums écrits en chaînes.
/// </summary>
[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(AppPreferences))]
internal partial class PreferencesJsonContext : JsonSerializerContext
{
}
