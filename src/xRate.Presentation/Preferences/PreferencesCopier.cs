using System.Text.Json;
using xRate.Core.Settings;

namespace xRate.Presentation.Preferences;

/// <summary>Deep copy of <see cref="AppPreferences"/> (generated JSON round trip, no reflection).</summary>
internal static class PreferencesCopier
{
    public static AppPreferences Copy(AppPreferences source)
    {
        ArgumentNullException.ThrowIfNull(source);
        string json = JsonSerializer.Serialize(source, PreferencesCopyJsonContext.Default.AppPreferences);
        return JsonSerializer.Deserialize(json, PreferencesCopyJsonContext.Default.AppPreferences)
            ?? throw new InvalidOperationException("Preferences copy failed.");
    }
}
