using System.Globalization;
using System.Text.Json;
using xRate.Core.Helpers;
using xRate.Core.Services;

namespace xRate.Core.Settings;

/// <summary>
/// Lecture / écriture de preferences.json, partagé entre l'app et l'extension.
/// - Fichier absent : préférences créées depuis settings.json v1 (lu seulement, jamais modifié) et la région.
/// - Fichier corrompu : copie en « preferences.json.bak » (app seulement : jamais par l'extension, phase 11) puis mêmes
///   préférences initiales.
/// - Écriture atomique (<see cref="AtomicFile"/>) ; relecture quand la date de modification change
///   (écriture par l'autre process), vérifiée au plus une fois par <see cref="ReloadCheckInterval"/>.
/// - Phase 7 : <see cref="StartWatching()"/> surveille le fichier (<see cref="PreferencesFileWatcher"/>, anti-rebond
///   <see cref="ExternalChangeDebounce"/>) : une écriture par l'autre process est rechargée tout de suite et lève
///   <see cref="Changed"/>. Nos propres écritures sont ignorées : leur date (relevée par <see cref="AtomicFile"/>)
///   est mémorisée et la date du fichier n'a donc pas changé. <see cref="ReadLatest"/> relit sans attendre
///   l'intervalle (lecture juste avant une écriture regroupée, pour ne pas écraser l'autre process).
/// - Thread-safe ; <see cref="Changed"/> est levé hors verrou, sur le thread qui a constaté le changement.
/// - Revue phase 11 : <see cref="AcquireEditLockAsync"/> fournit le verrou inter-process de preferences.json
///   (<see cref="PreferencesFileLock"/>), à tenir autour d'un cycle ReadLatest → SaveAsync (PreferencesUpdater).
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1001",
    Justification = "Dispose libère la surveillance du fichier (watcher + minuterie). _saveLock (SemaphoreSlim sans AvailableWaitHandle, aucune ressource native) n'est volontairement pas libéré : une sauvegarde en cours peut encore le relâcher après Dispose ; service de durée de vie = process.")]
public sealed class PreferencesService : IPreferencesService, IDisposable
{
    /// <summary>Anti-rebond de la surveillance du fichier (rafale d'événements d'une écriture atomique).</summary>
    internal static readonly TimeSpan ExternalChangeDebounce = TimeSpan.FromMilliseconds(250);

    /// <summary>Minimum delay between two checks of the file modification date.</summary>
    internal static readonly TimeSpan ReloadCheckInterval = TimeSpan.FromSeconds(1);

    internal const string BackupSuffix = ".bak";

    private readonly string _preferencesPath;
    private readonly string _legacySettingsPath;
    private readonly TimeProvider _timeProvider;
    private readonly RegionInfo? _region;
    private readonly Func<string, UserSettings?> _readLegacySettings;
    private readonly bool _backUpCorruptFile;
    private readonly string _editLockName;
    private readonly TimeSpan _editLockTimeout;

    private readonly object _gate = new();
    private readonly SemaphoreSlim _saveLock = new(1, 1);

    private AppPreferences? _current;
    private long _fileStampTicks;
    private DateTimeOffset _nextCheckUtc;
    private PreferencesFileWatcher? _watcher;
    private bool _disposed;

    public PreferencesService()
        : this(PathHelper.GetPreferencesPath(), PathHelper.GetSettingsPath(), TimeProvider.System)
    {
    }

    /// <summary>Explicit paths, clock and region (unit tests). <paramref name="region"/> null = Windows region.</summary>
    /// <param name="readLegacySettings">Reader of settings.json v1 at first launch; null = <see cref="LegacySettingsReader.TryRead(string)"/>.</param>
    /// <param name="backUpCorruptFile">False: an unreadable file is not copied to <see cref="BackupPath"/> (extension).</param>
    /// <param name="editLockName">Cross-process lock of <see cref="AcquireEditLockAsync"/>; null = <see cref="PreferencesFileLock.DefaultLockName"/>.</param>
    /// <param name="editLockTimeout">Its maximum wait; null = <see cref="PreferencesFileLock.DefaultTimeout"/>.</param>
    internal PreferencesService(string preferencesPath, string legacySettingsPath, TimeProvider timeProvider, RegionInfo? region = null,
        Func<string, UserSettings?>? readLegacySettings = null, bool backUpCorruptFile = true,
        string? editLockName = null, TimeSpan? editLockTimeout = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(preferencesPath);
        ArgumentException.ThrowIfNullOrEmpty(legacySettingsPath);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _preferencesPath = preferencesPath;
        _legacySettingsPath = legacySettingsPath;
        _timeProvider = timeProvider;
        _region = region;
        _readLegacySettings = readLegacySettings ?? LegacySettingsReader.TryRead;
        _backUpCorruptFile = backUpCorruptFile;
        _editLockName = string.IsNullOrEmpty(editLockName) ? PreferencesFileLock.DefaultLockName : editLockName;
        _editLockTimeout = editLockTimeout ?? PreferencesFileLock.DefaultTimeout;
    }

    /// <summary>True when an unreadable file is copied to <see cref="BackupPath"/> (app); false for the extension.</summary>
    internal bool BacksUpCorruptFile => _backUpCorruptFile;

    /// <summary>
    /// Phase 11 review: cross-process lock of preferences.json (<see cref="PreferencesFileLock"/>, shared with the
    /// targeted editors of the extension), held by the caller around ReadLatest + SaveAsync. Null when not acquired in
    /// time (non-blocking fallback). Never taken by this service itself.
    /// </summary>
    public Task<IDisposable?> AcquireEditLockAsync(CancellationToken ct = default) =>
        PreferencesFileLock.TryAcquireAsync(_editLockName, _editLockTimeout, ct);

    public event EventHandler? Changed;

    internal string BackupPath => _preferencesPath + BackupSuffix;

    public AppPreferences Current => Read(force: false);

    /// <summary>
    /// <see cref="Current"/> after checking the file date right now (no <see cref="ReloadCheckInterval"/> throttling);
    /// raises <see cref="Changed"/> when the other process wrote the file.
    /// </summary>
    public AppPreferences ReadLatest() => Read(force: true);

    /// <summary>True while the file is watched (<see cref="StartWatching()"/>).</summary>
    public bool IsWatching
    {
        get { lock (_gate) return _watcher is not null; }
    }

    /// <summary>
    /// Watches preferences.json: a write by another process (Command Palette extension) is reloaded
    /// <see cref="ExternalChangeDebounce"/> after its last file event and raises <see cref="Changed"/>; our own
    /// writes raise nothing more. Never creates the file nor its folder: false when the folder does not exist
    /// or watching is refused (on-demand reload only, as before). Idempotent.
    /// </summary>
    public bool StartWatching() => StartWatching(ExternalChangeDebounce);

    /// <summary><see cref="StartWatching()"/> with an explicit debounce (unit tests).</summary>
    internal bool StartWatching(TimeSpan debounce)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _watcher ??= PreferencesFileWatcher.TryCreate(_preferencesPath, debounce, OnFileChangedOnDisk);
            return _watcher is not null;
        }
    }

    /// <summary>Stops watching the file. The service still reads and writes on demand.</summary>
    public void Dispose()
    {
        PreferencesFileWatcher? watcher;
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            watcher = _watcher;
            _watcher = null;
        }
        watcher?.Dispose();
    }

    private AppPreferences Read(bool force)
    {
        AppPreferences result;
        bool reloaded;
        lock (_gate)
        {
            reloaded = RefreshIfNeeded(force);
            result = _current!;
        }

        if (reloaded) Changed?.Invoke(this, EventArgs.Empty);
        return result;
    }

    /// <summary>Debounced file event: reloads only when the date differs from our last read or write.</summary>
    private void OnFileChangedOnDisk() => _ = ReadLatest();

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

    /// <summary>
    /// Loads on first access, then reloads when the file date changed (checked at most once per
    /// <see cref="ReloadCheckInterval"/>, unless <paramref name="force"/>). Returns true on reload. Caller holds <see cref="_gate"/>.
    /// </summary>
    private bool RefreshIfNeeded(bool force)
    {
        if (_current == null)
        {
            Load();
            return false;
        }

        var now = _timeProvider.GetUtcNow();
        if (!force && now < _nextCheckUtc) return false;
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

            // Phase 11: the extension never writes the backup (it belongs to the app, PHASE11-EXT V14).
            if (loaded == null && _backUpCorruptFile) BackUpCorruptFile(json);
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
        // Lecture seule. Phase 10 : un settings.json illisible (vide, tronqué, null, mal typé : souvent une écriture
        // non atomique de l'ancienne extension en cours) est relu brièvement, puis traité comme absent (défauts
        // régionaux) au lieu de graver EUR → USD comme s'il s'agissait du choix de l'utilisateur.
        UserSettings? legacy = _readLegacySettings(_legacySettingsPath);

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
