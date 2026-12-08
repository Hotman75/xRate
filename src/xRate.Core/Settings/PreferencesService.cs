using System.Globalization;
using System.Text.Json;
using xRate.Core.Helpers;
using xRate.Core.Services;

namespace xRate.Core.Settings;

/// <summary>
/// Reads / writes preferences.json, shared between the app and the extension.
/// - File missing: preferences created from the v1 settings.json (read only, never modified) and the region.
/// - Corrupt file: copied to "preferences.json.bak" (app only: never by the extension), then the same
///   initial preferences.
/// - Atomic write (<see cref="AtomicFile"/>); re-read when the modification date changes
///   (write by the other process), checked at most once per <see cref="ReloadCheckInterval"/>.
/// - <see cref="StartWatching()"/> watches the file (<see cref="PreferencesFileWatcher"/>, debounce
///   <see cref="ExternalChangeDebounce"/>): a write by the other process is reloaded right away and raises
///   <see cref="Changed"/>. Our own writes are ignored: their date (taken by <see cref="AtomicFile"/>)
///   is remembered, so the file date has not changed. <see cref="ReadLatest"/> re-reads without waiting for
///   the interval (read just before a batched write, so as not to overwrite the other process).
/// - Thread-safe; <see cref="Changed"/> is raised outside the lock, on the thread that noticed the change.
/// - <see cref="AcquireEditLockAsync"/> provides the cross-process lock of preferences.json
///   (<see cref="PreferencesFileLock"/>), to hold around a ReadLatest → SaveAsync cycle (PreferencesUpdater).
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1001",
    Justification = "Dispose releases the file watching (watcher + timer). _saveLock (SemaphoreSlim without AvailableWaitHandle, no native resource) is deliberately not disposed: a save in progress may still release it after Dispose; the service lives as long as the process.")]
public sealed class PreferencesService : IPreferencesService, IDisposable
{
    /// <summary>Debounce of the file watching (burst of events from an atomic write).</summary>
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
    private bool _currentIsStored; // _current was read from (or written to) preferences.json, not the initial preferences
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
    /// Cross-process lock of preferences.json (<see cref="PreferencesFileLock"/>, shared with the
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

    /// <summary>
    /// <see cref="ReadLatest"/> when the preferences come from a valid preferences.json (read or written by this
    /// service); null when the file is missing or invalid and <see cref="Current"/> holds the initial preferences
    /// built in memory (settings.json v1 and region). Never writes.
    /// </summary>
    public AppPreferences? ReadLatestStored()
    {
        AppPreferences result;
        bool reloaded;
        bool stored;
        lock (_gate)
        {
            reloaded = RefreshIfNeeded(force: true);
            result = _current!;
            stored = _currentIsStored;
        }

        if (reloaded) Changed?.Invoke(this, EventArgs.Empty);
        return stored ? result : null;
    }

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
                // Write failed: keep the old date so as not to re-read a file that is not ours.
                if (stampUtc is { } stamp) _fileStampTicks = stamp.Ticks;
                // _current is now p: stored only when the file really holds it.
                _currentIsStored = stampUtc is not null;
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
        // Date taken BEFORE the read: a concurrent write will be seen at the next check.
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

            // The extension never writes the backup (it belongs to the app).
            if (loaded == null && _backUpCorruptFile) BackUpCorruptFile(json);
        }

        _currentIsStored = loaded != null;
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

    /// <summary>
    /// A fresh copy of the initial preferences of a missing file, as <see cref="Current"/> serves them (settings.json v1
    /// read only, Windows region, sanitized): what the app writes on its first save, and what the standalone extension
    /// writes when its first edit creates preferences.json. Reads no service state, never writes.
    /// </summary>
    internal AppPreferences BuildInitialPreferences() => PreferencesSanitizer.Sanitize(CreateInitialPreferences());

    private AppPreferences CreateInitialPreferences()
    {
        // Read only. An unreadable settings.json (empty, truncated, null, mistyped: often a non-atomic write
        // by the old extension in progress) is briefly re-read, then treated as missing (regional
        // defaults) instead of engraving EUR → USD as if it were the user's choice.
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
