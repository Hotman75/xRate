namespace xRate.Core.Settings;

/// <summary>
/// Watches a file (preferences.json) and reports its changes after a debounce:
/// a burst of events (atomic write = temporary file creation, rename, attributes) yields a single call
/// to <c>onChanged</c>, on the thread pool, <see cref="Debounce"/> after the last event.
/// Does not tell who wrote: the caller ignores its own writes (modification date).
/// The folder must exist (<see cref="TryCreate"/> returns null otherwise); nothing is ever created.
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

    /// <summary>Delay between the last event and the call.</summary>
    public TimeSpan Debounce { get; }

    /// <summary>
    /// Watches <paramref name="filePath"/>; null if its folder does not exist or if watching is denied
    /// (the service then falls back to on-demand re-reads).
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
    /// Buffer overflow or folder removed: watching may have stopped. The watcher is recreated (without creating anything
    /// on disk; if denied, the service falls back to on-demand re-reads), then the file is re-read as a precaution
    /// (the modification date decides).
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
