using System.Text.Json;
using xRate.Core.Settings;

namespace xRate.Presentation.Preferences;

/// <summary>Copie profonde de <see cref="AppPreferences"/> (aller-retour JSON généré, sans réflexion).</summary>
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
