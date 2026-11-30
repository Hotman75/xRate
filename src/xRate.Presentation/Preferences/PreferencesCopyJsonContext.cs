using System.Text.Json.Serialization;
using xRate.Core.Settings;

namespace xRate.Presentation.Preferences;

/// <summary>
/// Sérialisation de <see cref="AppPreferences"/> par génération de source (trim/AOT), utilisée
/// uniquement pour copier les préférences en profondeur (mêmes options que preferences.json).
/// </summary>
[JsonSourceGenerationOptions(UseStringEnumConverter = true)]
[JsonSerializable(typeof(AppPreferences))]
internal partial class PreferencesCopyJsonContext : JsonSerializerContext
{
}
