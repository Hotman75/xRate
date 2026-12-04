using System.Text.Json;
using xRate.Core.Helpers;

namespace xRate.Core.Conversions;

/// <summary>
/// Conversion history stored in conversions.json (phase 7b §2.5, app only; the demo mode uses
/// <see cref="InMemoryConversionHistory"/>).
/// <list type="bullet">
/// <item>Newest first, at most <see cref="IConversionHistory.MaxItems"/>; a consecutive duplicate is ignored.</item>
/// <item>"Keep conversion history" off (<c>keepHistory</c> false): <see cref="AddAsync"/> records nothing, in memory or
/// on disk. Remove and Clear still work.</item>
/// <item>Loaded once, lazily (first access); missing, unreadable or corrupted file = empty list (the next write
/// replaces it); invalid entries skipped.</item>
/// <item>Atomic writes (<see cref="AtomicFile"/>), one at a time, source-generated JSON
/// (<see cref="ConversionHistoryJsonContext"/>). A failed write keeps the entries in memory.</item>
/// <item>Thread-safe; <see cref="Changed"/> is raised outside the lock, on the calling thread.</item>
/// </list>
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1001",
    Justification = "_writeLock (SemaphoreSlim sans AvailableWaitHandle, aucune ressource native) n'est volontairement pas libéré ; service de durée de vie = process.")]
public sealed class ConversionHistoryStore : IConversionHistory
{
    private readonly string _path;
    private readonly Func<bool> _keepHistory;
    private readonly Lock _lock = new();
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private List<ConversionRecord>? _items;

    /// <param name="path">Path of conversions.json.</param>
    /// <param name="keepHistory">Reads "Keep conversion history" (<c>AppPreferences.KeepConversionHistory</c>) at each add.</param>
    public ConversionHistoryStore(string path, Func<bool> keepHistory)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentNullException.ThrowIfNull(keepHistory);
        _path = path;
        _keepHistory = keepHistory;
    }

    public event EventHandler? Changed;

    public IReadOnlyList<ConversionRecord> Items
    {
        get
        {
            lock (_lock) return [.. Loaded()];
        }
    }

    public async Task<bool> AddAsync(ConversionRecord record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        ct.ThrowIfCancellationRequested();
        if (!_keepHistory()) return false;

        bool added = await MutateAsync(items =>
        {
            if (items.Count > 0 && items[0].IsSameConversion(record)) return false;
            items.Insert(0, record);
            if (items.Count > IConversionHistory.MaxItems)
                items.RemoveRange(IConversionHistory.MaxItems, items.Count - IConversionHistory.MaxItems);
            return true;
        }, ct).ConfigureAwait(false);

        if (added) Changed?.Invoke(this, EventArgs.Empty);
        return added;
    }

    public async Task<bool> RemoveAsync(ConversionRecord record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        ct.ThrowIfCancellationRequested();

        bool removed = await MutateAsync(items => items.Remove(record), ct).ConfigureAwait(false);
        if (removed) Changed?.Invoke(this, EventArgs.Empty);
        return removed;
    }

    public async Task ClearAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        bool cleared = await MutateAsync(items =>
        {
            if (items.Count == 0) return false;
            items.Clear();
            return true;
        }, ct).ConfigureAwait(false);
        if (cleared) Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Applies <paramref name="change"/> under the lock and writes the file when it returns true.</summary>
    private async Task<bool> MutateAsync(Func<List<ConversionRecord>, bool> change, CancellationToken ct)
    {
        await _writeLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            string json;
            lock (_lock)
            {
                var items = Loaded();
                if (!change(items)) return false;
                json = JsonSerializer.Serialize(
                    new ConversionHistoryFile { Items = [.. items] },
                    ConversionHistoryJsonContext.Default.ConversionHistoryFile);
            }

            await WriteAsync(json).ConfigureAwait(false);
            return true;
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private async Task WriteAsync(string json)
    {
        try
        {
            string? directory = Path.GetDirectoryName(Path.GetFullPath(_path));
            if (directory != null) Directory.CreateDirectory(directory);
            if (await AtomicFile.WriteAllTextAsync(_path, json).ConfigureAwait(false) is null)
                System.Diagnostics.Debug.WriteLine($"ConversionHistoryStore: unable to write '{_path}'.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Debug.WriteLine($"ConversionHistoryStore: unable to write '{_path}': {ex.Message}");
        }
    }

    /// <summary>Entries, loaded on first use. Caller holds <see cref="_lock"/>.</summary>
    private List<ConversionRecord> Loaded() => _items ??= Load(_path);

    internal static List<ConversionRecord> Load(string path)
    {
        if (!AtomicFile.TryReadAllText(path, out var json)) return [];

        ConversionHistoryFile? file;
        try
        {
            file = JsonSerializer.Deserialize(json, ConversionHistoryJsonContext.Default.ConversionHistoryFile);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or ArgumentException or InvalidOperationException)
        {
            System.Diagnostics.Debug.WriteLine($"ConversionHistoryStore: invalid '{path}': {ex.Message}");
            return [];
        }

        var result = new List<ConversionRecord>();
        if (file?.Items is null) return result;
        foreach (var item in file.Items)
        {
            if (result.Count == IConversionHistory.MaxItems) break;
            if (!IsValid(item)) continue;
            result.Add(item);
        }
        return result;
    }

    private static bool IsValid(ConversionRecord? r) =>
        r is not null
        && r.Expression is not null && !string.IsNullOrWhiteSpace(r.From) && !string.IsNullOrWhiteSpace(r.To)
        && double.IsFinite(r.Amount) && double.IsFinite(r.Result) && double.IsFinite(r.Rate)
        && Enum.IsDefined(r.Origin);
}
