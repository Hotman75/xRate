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

    /// <summary>Explicit path of the settings file (unit tests).</summary>
    internal SettingsService(string settingsFilePath)
    {
        _settingsFilePath = settingsFilePath;
    }

    /// <summary>
    /// True when the last read of <see cref="GetSettings"/> came from the file (readable, non-null JSON object; unknown
    /// codes are still replaced by the defaults); false when the file was missing or unreadable and the EUR / USD
    /// defaults were returned, and before the first read; true after a successful <see cref="SaveSettingsAsync"/>. Lets a
    /// caller tell a saved pair from the defaults. Read and written under a lock (the save sets it after its await, on
    /// another thread).
    /// </summary>
    public bool HasStoredSettings
    {
        get { lock (_storedLock) return _hasStoredSettings; }
        private set { lock (_storedLock) _hasStoredSettings = value; }
    }

    private readonly object _storedLock = new();
    private bool _hasStoredSettings;

    public UserSettings GetSettings(bool forceReload = false)
    {
        if (_currentSettings != null && !forceReload)
            return _currentSettings;

        bool stored = false;
        if (AtomicFile.TryReadAllText(_settingsFilePath, out var json))
        {
            try
            {
                UserSettings? loaded = JsonSerializer.Deserialize(json, SettingsJsonContext.Default.UserSettings);
                _currentSettings = Validate(loaded);
                stored = loaded != null;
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

        HasStoredSettings = stored;
        return _currentSettings;
    }

    /// <summary>
    /// A hand-edited settings.json must only produce known codes:
    /// any unknown code is replaced by the corresponding default value.
    /// Not private: reused as is by <see cref="Settings.LegacySettingsReader"/>.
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
    /// Writes settings.json (unchanged v1 format with two fields) via <see cref="AtomicFile"/>, creating the parent
    /// folder if missing. The <see cref="GetSettings"/> cache takes the submitted values whatever happens (v1.1).
    /// Returns true only if the file was actually replaced; an error is logged, never thrown.
    /// </summary>
    public async Task<bool> SaveSettingsAsync(UserSettings settings)
    {
        try
        {
            _currentSettings = settings;
            var json = JsonSerializer.Serialize(_currentSettings, SettingsJsonContext.Default.UserSettings);

            string? directory = Path.GetDirectoryName(Path.GetFullPath(_settingsFilePath));
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

            if (await AtomicFile.WriteAllTextAsync(_settingsFilePath, json).ConfigureAwait(false) is not null)
            {
                HasStoredSettings = true;
                return true;
            }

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