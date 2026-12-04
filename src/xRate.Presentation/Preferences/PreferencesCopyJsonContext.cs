using System.Text.Json.Serialization;
using xRate.Core.Settings;

namespace xRate.Presentation.Preferences;

/// <summary>
/// Serialization of <see cref="AppPreferences"/> by source generation (trim/AOT), used
/// only to deep copy the preferences (same options as preferences.json).
/// </summary>
[JsonSourceGenerationOptions(UseStringEnumConverter = true)]
[JsonSerializable(typeof(AppPreferences))]
internal partial class PreferencesCopyJsonContext : JsonSerializerContext
{
}
