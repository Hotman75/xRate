using System.Globalization;
using System.Text.Json;
using xRate.Core.Helpers;
using xRate.Core.Services;

namespace xRate.Core.Settings;

/// <summary>
/// Lecture / écriture de preferences.json, partagé entre l'app et l'extension.
/// - Fichier absent : préférences créées depuis settings.json v1 (lu seulement, jamais modifié) et la région.
/// - Fichier corrompu : copie en « preferences.json.bak » puis mêmes préférences initiales.
/// - Écriture atomique (<see cref="AtomicFile"/>) ; relecture quand la date de modification change
///   (écriture par l'autre process), vérifiée au plus une fois par <see cref="ReloadCheckInterval"/>.
/// - Thread-safe ; <see cref="Changed"/> est levé hors verrou, sur le thread qui a constaté le changement.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1001",
    Justification = "SemaphoreSlim sans AvailableWaitHandle : aucune ressource native ; service de durée de vie = process.")]
public sealed class PreferencesService : IPreferencesService
{
    /// <summary>Minimum delay between two checks of the file modification date.</summary>
    internal static readonly TimeSpan ReloadCheckInterval = TimeSpan.FromSeconds(1);

    internal const string BackupSuffix = ".bak";

    private readonly string _preferencesPath;
    private readonly string _legacySettingsPath;
    private readonly TimeProvider _timeProvider;
    private readonly RegionInfo? _region;

    private readonly object _gate = new();
    private readonly SemaphoreSlim _saveLock = new(1, 1);

    private AppPreferences? _current;
    private long _fileStampTicks;
    private DateTimeOffset _nextCheckUtc;

    public PreferencesService()
        : this(PathHelper.GetPreferencesPath(), PathHelper.GetSettingsPath(), TimeProvider.System)
    {
    }

    /// <summary>Explicit paths, clock and region (unit tests). <paramref name="region"/> null = Windows region.</summary>
    internal PreferencesService(string preferencesPath, string legacySettingsPath, TimeProvider timeProvider, RegionInfo? region = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(preferencesPath);
        ArgumentException.ThrowIfNullOrEmpty(legacySettingsPath);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _preferencesPath = preferencesPath;
        _legacySettingsPath = legacySettingsPath;
        _timeProvider = timeProvider;
        _region = region;
    }

    public event EventHandler? Changed;

    internal string BackupPath => _preferencesPath + BackupSuffix;

    public AppPreferences Current
    {
        get
        {
            AppPreferences result;
            bool reloaded;
            lock (_gate)
            {
                reloaded = RefreshIfNeeded();
                result = _current!;
            }

            if (reloaded) Changed?.Invoke(this, EventArgs.Empty);
            return result;
        }
    }

    public async Task SaveAsync(AppPreferences p, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(p);

        await _saveLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            string json = JsonSerializer.Serialize(p, PreferencesJsonContext.Default.AppPreferences);
            DateTime? stampUtc = null;
            try
            {
                string? directory = Path.GetDirectoryName(Path.GetFullPath(_preferencesPath));
                if (directory != null) Directory.CreateDirectory(directory);
                stampUtc = await AtomicFile.WriteAllTextAsync(_preferencesPath, json).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                System.Diagnostics.Debug.WriteLine($"PreferencesService: unable to save preferences: {ex.Message}");
            }

            lock (_gate)
            {
                _current = p;
                // Écriture échouée : on garde l'ancienne date pour ne pas relire un fichier qui n'est pas le nôtre.
                if (stampUtc is { } stamp) _fileStampTicks = stamp.Ticks;
                _nextCheckUtc = _timeProvider.GetUtcNow() + ReloadCheckInterval;
            }
        }
        finally
        {
            _saveLock.Release();
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Loads on first access, then reloads when the file date changed. Returns true on reload. Caller holds <see cref="_gate"/>.</summary>
    private bool RefreshIfNeeded()
    {
        if (_current == null)
        {
            Load();
            return false;
        }

        var now = _timeProvider.GetUtcNow();
        if (now < _nextCheckUtc) return false;
        _nextCheckUtc = now + ReloadCheckInterval;

        if (ReadFileStampTicks() is not { } stamp || stamp == _fileStampTicks) return false;

        Load();
        return true;
    }

    private void Load()
    {
        // Date relevée AVANT la lecture : une écriture concurrente sera vue au prochain contrôle.
        _fileStampTicks = ReadFileStampTicks() ?? _fileStampTicks;
        _nextCheckUtc = _timeProvider.GetUtcNow() + ReloadCheckInterval;

        AppPreferences? loaded = null;
        if (AtomicFile.TryReadAllText(_preferencesPath, out var json))
        {
            try
            {
                loaded = JsonSerializer.Deserialize(json, PreferencesJsonContext.Default.AppPreferences);
            }
            catch (Exception ex) when (ex is JsonException or NotSupportedException or ArgumentException or InvalidOperationException)
            {
                System.Diagnostics.Debug.WriteLine($"PreferencesService: invalid preferences.json: {ex.Message}");
            }

            if (loaded == null) BackUpCorruptFile(json);
        }

        if (loaded == null)
        {
            loaded = CreateInitialPreferences();
        }
        else
        {
            PreferencesMigrator.Upgrade(loaded);
        }

        _current = PreferencesSanitizer.Sanitize(loaded);
    }

    private AppPreferences CreateInitialPreferences()
    {
        UserSettings? legacy = null;
        if (File.Exists(_legacySettingsPath))
        {
            // Lecture seule : SettingsService.GetSettings n'écrit jamais.
            legacy = new SettingsService(_legacySettingsPath).GetSettings(forceReload: true);
        }

        return PreferencesMigrator.FromLegacy(legacy, _region ?? GetWindowsRegion());
    }

    private void BackUpCorruptFile(string content)
    {
        try
        {
            File.WriteAllText(BackupPath, content);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Debug.WriteLine($"PreferencesService: unable to back up corrupt file: {ex.Message}");
        }
    }

    /// <summary>Last write time (UTC ticks); a missing file gives a constant value. Null if unreadable.</summary>
    private long? ReadFileStampTicks()
    {
        try
        {
            return File.GetLastWriteTimeUtc(_preferencesPath).Ticks;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static RegionInfo GetWindowsRegion()
    {
        try
        {
            return RegionInfo.CurrentRegion;
        }
        catch (ArgumentException)
        {
            return new RegionInfo("US");
        }
    }
}
