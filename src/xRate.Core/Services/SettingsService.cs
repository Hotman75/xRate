using System.Text.Json;
using xRate.Core.Helpers;

namespace xRate.Core.Services;

public class UserSettings
{
    public string DefaultFrom { get; set; } = "EUR";
    public string DefaultTo { get; set; } = "USD";
}

public class SettingsService
{
    private readonly string _settingsFilePath;
    private UserSettings? _currentSettings;

    public SettingsService() : this(PathHelper.GetSettingsPath())
    {
    }

    /// <summary>Chemin explicite du fichier de réglages (tests unitaires).</summary>
    internal SettingsService(string settingsFilePath)
    {
        _settingsFilePath = settingsFilePath;
    }

    public UserSettings GetSettings(bool forceReload = false)
    {
        if (_currentSettings != null && !forceReload)
            return _currentSettings;

        if (AtomicFile.TryReadAllText(_settingsFilePath, out var json))
        {
            try
            {
                _currentSettings = Validate(JsonSerializer.Deserialize(json, SettingsJsonContext.Default.UserSettings));
            }
            catch
            {
                _currentSettings = new UserSettings();
            }
        }
        else
        {
            _currentSettings = new UserSettings();
        }

        return _currentSettings;
    }

    /// <summary>
    /// Un settings.json modifié à la main ne doit produire que des codes connus :
    /// tout code inconnu est remplacé par la valeur par défaut correspondante.
    /// Interne (et non privée) : réutilisée telle quelle par <see cref="Settings.LegacySettingsReader"/>.
    /// </summary>
    internal static UserSettings Validate(UserSettings? loaded)
    {
        var defaults = new UserSettings();
        if (loaded == null) return defaults;

        return new UserSettings
        {
            DefaultFrom = NormalizeCode(loaded.DefaultFrom, defaults.DefaultFrom),
            DefaultTo = NormalizeCode(loaded.DefaultTo, defaults.DefaultTo)
        };
    }

    private static string NormalizeCode(string? code, string fallback)
    {
        var normalized = code?.Trim().ToUpperInvariant();
        return CurrencyService.IsValidCurrencyCode(normalized) ? normalized! : fallback;
    }

    /// <summary>
    /// Écrit settings.json (format v1 à deux champs, inchangé) via <see cref="AtomicFile"/>, en créant le dossier
    /// parent s'il manque. Le cache de <see cref="GetSettings"/> prend les valeurs soumises quoi qu'il arrive (v1.1).
    /// Renvoie true seulement si le fichier a bien été remplacé ; une erreur est journalisée, jamais levée.
    /// </summary>
    public async Task<bool> SaveSettingsAsync(UserSettings settings)
    {
        try
        {
            _currentSettings = settings;
            var json = JsonSerializer.Serialize(_currentSettings, SettingsJsonContext.Default.UserSettings);

            string? directory = Path.GetDirectoryName(Path.GetFullPath(_settingsFilePath));
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

            if (await AtomicFile.WriteAllTextAsync(_settingsFilePath, json).ConfigureAwait(false) is not null) return true;

            System.Diagnostics.Debug.WriteLine($"Error saving settings: unable to replace '{_settingsFilePath}'.");
            return false;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error saving settings: {ex.Message}");
            return false;
        }
    }
}