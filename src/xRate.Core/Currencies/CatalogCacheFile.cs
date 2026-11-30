using System.Text.Json.Serialization;

namespace xRate.Core.Currencies;

/// <summary>Content of currencies.json (shared by the app and the extension, written via AtomicFile).</summary>
internal sealed class CatalogCacheFile
{
    /// <summary>Time of the API download (UTC).</summary>
    [JsonPropertyName("fetchedAtUtc")]
    public DateTimeOffset FetchedAtUtc { get; set; }

    /// <summary>Entries as returned by the API.</summary>
    [JsonPropertyName("currencies")]
    public List<FrankfurterCurrencyDto>? Currencies { get; set; }
}
