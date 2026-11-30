using System.Text.Json;
using xRate.Core.Alerts;
using xRate.Core.Currencies;
using xRate.Core.Helpers;

namespace xRate.Core.History;

/// <summary>
/// Local cache of the series: one file per pair, <c>history/{BASE}-{QUOTE}.json</c>.
/// <list type="bullet">
/// <item>The directory is created on the first write.</item>
/// <item>Atomic writes (<see cref="AtomicFile"/>), source-generated JSON (<see cref="HistoryJsonContext"/>).</item>
/// <item>Tolerant reads: a missing, unreadable, corrupted or foreign file reads as "no cache" (it is a cache:
/// the next write replaces it); invalid points are dropped, points are sorted and deduplicated.</item>
/// <item><see cref="UpdateAsync"/> and <see cref="PurgeAsync"/> are serialized inside the process (semaphore)
/// and across processes (named mutex <see cref="DefaultLockName"/>: the app and the extension share the
/// directory). When the mutex cannot be acquired in time, the operation proceeds anyway: writes stay atomic,
/// at worst one process overwrites the other's merge (a cache, refilled at the next refresh).</item>
/// <item><see cref="PurgeAsync"/> deletes the files not read for a given period.</item>
/// </list>
/// Never throws on I/O errors.
/// </summary>
internal sealed class HistoryStore
{
    /// <summary>Cross-process lock shared by the app and the extension.</summary>
    public const string DefaultLockName = @"Local\xRate.History";

    /// <summary>Maximum wait for the cross-process lock.</summary>
    public static readonly TimeSpan DefaultLockTimeout = TimeSpan.FromSeconds(10);

    private const string Extension = ".json";

    private readonly string _directory;
    private readonly string _lockName;
    private readonly TimeSpan _lockTimeout;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public HistoryStore() : this(PathHelper.GetHistoryDirectory())
    {
    }

    /// <summary>Explicit directory (unit tests).</summary>
    public HistoryStore(string directory) : this(directory, DefaultLockName)
    {
    }

    /// <summary>Explicit directory, lock name and timeout (unit tests).</summary>
    internal HistoryStore(string directory, string lockName, TimeSpan? lockTimeout = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(directory);
        ArgumentException.ThrowIfNullOrEmpty(lockName);
        _directory = directory;
        _lockName = lockName;
        _lockTimeout = lockTimeout ?? DefaultLockTimeout;
    }

    public string Directory => _directory;

    /// <summary>Path of the file of a pair.</summary>
    public string GetPath(CurrencyCode @base, CurrencyCode quote) =>
        Path.Combine(_directory, $"{@base.Value}-{quote.Value}{Extension}");

    /// <summary>Cached data of a pair, or null when absent or unusable.</summary>
    public HistoryFile? Load(CurrencyCode @base, CurrencyCode quote)
    {
        try
        {
            if (!AtomicFile.TryReadAllText(GetPath(@base, quote), out var json)) return null;
            var file = Deserialize(json);
            if (file is null) return null;
            if (!string.Equals(file.Base, @base.Value, StringComparison.Ordinal)
                || !string.Equals(file.Quote, quote.Value, StringComparison.Ordinal)) return null;

            file.Daily = Sanitize(file.Daily);
            file.Monthly = Sanitize(file.Monthly);
            return file;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"HistoryStore: unable to read {@base}-{quote}: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Loads the file of a pair, applies <paramref name="update"/> and saves the result (unless it returns null),
    /// under the in-process and cross-process locks. Returns the saved (or unchanged) content.
    /// </summary>
    public async Task<HistoryFile?> UpdateAsync(CurrencyCode @base, CurrencyCode quote, Func<HistoryFile?, HistoryFile?> update)
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        IDisposable? crossProcess = null;
        try
        {
            crossProcess = await AcquireCrossProcessLockAsync().ConfigureAwait(false);
            var current = Load(@base, quote);
            var updated = update(current);
            if (updated is null) return current;

            updated.SchemaVersion = HistoryFile.CurrentSchemaVersion;
            updated.Base = @base.Value;
            updated.Quote = quote.Value;
            await SaveAsync(updated).ConfigureAwait(false);
            return updated;
        }
        finally
        {
            crossProcess?.Dispose();
            _gate.Release();
        }
    }

    /// <summary>Synchronous <see cref="PurgeAsync"/> (blocks the caller: never call it from the UI thread).</summary>
    public int Purge(DateTimeOffset nowUtc, TimeSpan maxAge) =>
        PurgeAsync(nowUtc, maxAge).GetAwaiter().GetResult();

    /// <summary>
    /// Deletes the pair files whose last access (stamp in the file, or last write time when unreadable)
    /// is older than <paramref name="nowUtc"/> − <paramref name="maxAge"/>, plus orphan temporary files.
    /// Returns the number of pair files deleted. The file work runs on the thread pool.
    /// </summary>
    public async Task<int> PurgeAsync(DateTimeOffset nowUtc, TimeSpan maxAge)
    {
        if (!System.IO.Directory.Exists(_directory)) return 0;

        await _gate.WaitAsync().ConfigureAwait(false);
        IDisposable? crossProcess = null;
        try
        {
            crossProcess = await AcquireCrossProcessLockAsync().ConfigureAwait(false);
            return await Task.Run(() => PurgeFiles(nowUtc - maxAge)).ConfigureAwait(false);
        }
        finally
        {
            crossProcess?.Dispose();
            _gate.Release();
        }
    }

    /// <summary>Purge body; the caller holds the locks.</summary>
    private int PurgeFiles(DateTimeOffset threshold)
    {
        try
        {
            AtomicFile.CleanupStaleTempFiles(_directory);

            int deleted = 0;
            foreach (var path in System.IO.Directory.EnumerateFiles(_directory, "*" + Extension))
            {
                try
                {
                    if (!IsPairFileName(Path.GetFileName(path))) continue;
                    if (LastAccess(path) >= threshold) continue;
                    File.Delete(path);
                    deleted++;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // In use by the other process: retried at the next purge.
                }
            }
            return deleted;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"HistoryStore: purge failed: {ex.Message}");
            return 0;
        }
    }

    /// <summary>
    /// Cross-process lock, or null when it cannot be acquired (timeout, mutex error): the caller then proceeds
    /// under the in-process lock only. Never throws.
    /// </summary>
    private async Task<IDisposable?> AcquireCrossProcessLockAsync()
    {
        try
        {
            return await NamedMutexLock.AcquireAsync(_lockName, _lockTimeout, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"HistoryStore: cross-process lock unavailable: {ex.Message}");
            return null;
        }
    }

    private async Task SaveAsync(HistoryFile file)
    {
        try
        {
            System.IO.Directory.CreateDirectory(_directory);
            string json = JsonSerializer.Serialize(file, HistoryJsonContext.Default.HistoryFile);
            string path = Path.Combine(_directory, $"{file.Base}-{file.Quote}{Extension}");
            if (await AtomicFile.WriteAllTextAsync(path, json).ConfigureAwait(false) is null)
                System.Diagnostics.Debug.WriteLine($"HistoryStore: unable to write '{path}'.");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"HistoryStore: unable to write {file.Base}-{file.Quote}: {ex.Message}");
        }
    }

    private static HistoryFile? Deserialize(string json)
    {
        try
        {
            var file = JsonSerializer.Deserialize(json, HistoryJsonContext.Default.HistoryFile);
            return file is null || file.SchemaVersion > HistoryFile.CurrentSchemaVersion ? null : file;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>Drops an inconsistent section; keeps valid points only, sorted, one per date.</summary>
    private static HistorySection? Sanitize(HistorySection? section)
    {
        if (section is null || section.CoveredFrom > section.CoveredTo) return null;

        var byDate = new SortedDictionary<DateOnly, double>();
        foreach (var p in section.Points ?? [])
            if (p is not null && HistoryMerger.IsValid(p.Rate)) byDate[p.Date] = p.Rate;
        section.Points = [.. byDate.Select(kv => new HistoryPointDto { Date = kv.Key, Rate = kv.Value })];
        return section;
    }

    private static DateTimeOffset LastAccess(string path)
    {
        if (AtomicFile.TryReadAllText(path, out var json) && Deserialize(json) is { } file && file.LastAccessUtc != default)
            return file.LastAccessUtc;
        return new DateTimeOffset(File.GetLastWriteTimeUtc(path), TimeSpan.Zero);
    }

    /// <summary>True for "{BASE}-{QUOTE}.json" with valid currency codes.</summary>
    internal static bool IsPairFileName(string fileName)
    {
        if (!fileName.EndsWith(Extension, StringComparison.OrdinalIgnoreCase)) return false;
        string stem = fileName[..^Extension.Length];
        int dash = stem.IndexOf('-');
        if (dash <= 0 || dash != stem.LastIndexOf('-')) return false;
        return CurrencyCode.TryParse(stem[..dash], out _) && CurrencyCode.TryParse(stem[(dash + 1)..], out _);
    }
}
