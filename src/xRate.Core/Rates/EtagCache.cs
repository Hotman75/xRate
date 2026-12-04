using System.Collections.Concurrent;
using xRate.Core.Models;

namespace xRate.Core.Rates;

/// <summary>
/// Last ETag and body per request URL, for <c>If-None-Match</c> / 304 (docs/v2/api-notes.md §1.7).
/// In memory only, bounded: cleared when it holds more than <see cref="MaxEntries"/> URLs.
/// </summary>
internal sealed class EtagCache
{
    internal const int MaxEntries = 32;

    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.Ordinal);

    internal sealed record Entry(string ETag, RateResponse[] Body);

    public bool TryGet(string url, out Entry entry) => _entries.TryGetValue(url, out entry!);

    public void Store(string url, string? etag, RateResponse[] body)
    {
        if (string.IsNullOrEmpty(etag))
        {
            _entries.TryRemove(url, out _);
            return;
        }
        if (_entries.Count >= MaxEntries && !_entries.ContainsKey(url)) _entries.Clear();
        _entries[url] = new Entry(etag, body);
    }
}
