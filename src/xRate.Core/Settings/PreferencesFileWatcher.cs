namespace xRate.Core.Settings;

/// <summary>
/// Surveille un fichier (preferences.json) et signale ses modifications après un anti-rebond :
/// une rafale d'événements (écriture atomique = création du temporaire, renommage, attributs) donne un seul appel
/// de <c>onChanged</c>, sur le pool de threads, <see cref="Debounce"/> après le dernier événement.
/// Ne distingue pas l'auteur de l'écriture : l'appelant ignore ses propres écritures (date de modification).
/// Le dossier doit exister (<see cref="TryCreate"/> renvoie null sinon) ; rien n'est jamais créé.
/// </summary>
internal sealed class PreferencesFileWatcher : IDisposable
{
    private readonly string _directory;
    private readonly string _fileName;
    private FileSystemWatcher? _watcher; // recreated after an error (buffer overflow, folder removed)
    private readonly Timer _timer;
    private readonly Action _onChanged;
    private readonly object _gate = new();
    private bool _disposed;

    private PreferencesFileWatcher(string directory, string fileName, TimeSpan debounce, Action onChanged)
    {
        _directory = directory;
        _fileName = fileName;
        _onChanged = onChanged;
        Debounce = debounce;
        _timer = new Timer(static state => ((PreferencesFileWatcher)state!).Fire(), this, Timeout.Infinite, Timeout.Infinite);

        try
        {
            _watcher = CreateWatcher();
        }
        catch
        {
            _timer.Dispose();
            throw;
        }
    }

    /// <summary>Délai entre le dernier événement et l'appel.</summary>
    public TimeSpan Debounce { get; }

    /// <summary>
    /// Surveille <paramref name="filePath"/> ; null si son dossier n'existe pas ou si la surveillance est refusée
    /// (le service reste alors sur la relecture à la demande).
    /// </summary>
    public static PreferencesFileWatcher? TryCreate(string filePath, TimeSpan debounce, Action onChanged)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);
        ArgumentNullException.ThrowIfNull(onChanged);
        ArgumentOutOfRangeException.ThrowIfLessThan(debounce, TimeSpan.Zero);

        try
        {
            string fullPath = Path.GetFullPath(filePath);
            string? directory = Path.GetDirectoryName(fullPath);
            if (directory is null || !Directory.Exists(directory)) return null;

            return new PreferencesFileWatcher(directory, Path.GetFileName(fullPath), debounce, onChanged);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
                                       or PlatformNotSupportedException or NotSupportedException)
        {
            System.Diagnostics.Debug.WriteLine($"PreferencesFileWatcher: watching disabled: {ex.Message}");
            return null;
        }
    }

    public void Dispose()
    {
        FileSystemWatcher? watcher;
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            watcher = _watcher;
            _watcher = null;
        }
        DisposeWatcher(watcher);
        _timer.Dispose();
    }

    private void OnFileEvent(object sender, FileSystemEventArgs e) => Schedule();

    /// <summary>
    /// Tampon saturé ou dossier supprimé : la surveillance peut s'être arrêtée. On recrée le watcher (sans rien créer
    /// sur disque ; s'il est refusé, le service reste sur la relecture à la demande), puis on relit par précaution
    /// (la date de modification tranche).
    /// </summary>
    private void OnError(object sender, ErrorEventArgs e)
    {
        System.Diagnostics.Debug.WriteLine($"PreferencesFileWatcher: watcher error, recreating: {e.GetException().Message}");
        FileSystemWatcher? old;
        lock (_gate)
        {
            if (_disposed) return;
            old = _watcher;
            _watcher = null;
        }
        DisposeWatcher(old);

        FileSystemWatcher? fresh = null;
        try
        {
            if (Directory.Exists(_directory)) fresh = CreateWatcher();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
                                       or PlatformNotSupportedException or NotSupportedException)
        {
            System.Diagnostics.Debug.WriteLine($"PreferencesFileWatcher: watching disabled: {ex.Message}");
        }

        bool keep;
        lock (_gate)
        {
            keep = !_disposed;
            if (keep) _watcher = fresh;
        }
        if (!keep) DisposeWatcher(fresh);

        Schedule();
    }

    /// <summary>
    /// Watcher of the file, events wired and enabled. The filter is compared with the old and the new name of a rename:
    /// the atomic replacement (temporary file → preferences.json) is seen.
    /// </summary>
    private FileSystemWatcher CreateWatcher()
    {
        var watcher = new FileSystemWatcher(_directory, _fileName)
        {
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime,
            IncludeSubdirectories = false,
        };
        try
        {
            watcher.Changed += OnFileEvent;
            watcher.Created += OnFileEvent;
            watcher.Deleted += OnFileEvent;
            watcher.Renamed += OnFileEvent;
            watcher.Error += OnError;
            watcher.EnableRaisingEvents = true;
            return watcher;
        }
        catch
        {
            watcher.Dispose();
            throw;
        }
    }

    private void DisposeWatcher(FileSystemWatcher? watcher)
    {
        if (watcher is null) return;
        watcher.Error -= OnError;
        watcher.EnableRaisingEvents = false;
        watcher.Dispose();
    }

    private void Schedule()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _timer.Change(Debounce, Timeout.InfiniteTimeSpan);
        }
    }

    private void Fire()
    {
        lock (_gate)
        {
            if (_disposed) return;
        }

        try
        {
            _onChanged();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"PreferencesFileWatcher: change handler failed: {ex.Message}");
        }
    }
}
