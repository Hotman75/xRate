using System.Text.Json.Serialization;

namespace xRate.Core.Services;

/// <summary>
/// Sérialisation de settings.json par génération de source : compatible avec PublishTrimmed
/// (la sérialisation par réflexion est désactivée dans l'App publiée en Release).
/// </summary>
[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(UserSettings))]
internal partial class SettingsJsonContext : JsonSerializerContext
{
}
