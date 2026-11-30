using System.Text.Json.Serialization;

namespace xRate.Core.History;

/// <summary>Content of history/{BASE}-{QUOTE}.json (written via AtomicFile).</summary>
internal sealed class HistoryFile
{
    public const int CurrentSchemaVersion = 1;

    [JsonPropertyName("schema")]
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    [JsonPropertyName("base")]
    public string Base { get; set; } = string.Empty;

    [JsonPropertyName("quote")]
    public string Quote { get; set; } = string.Empty;

    /// <summary>Last time the pair was read or refreshed (UTC); used by the 90-day purge.</summary>
    [JsonPropertyName("lastAccessUtc")]
    public DateTimeOffset LastAccessUtc { get; set; }

    /// <summary>Daily points (1W / 1M / 1Y and sparklines).</summary>
    [JsonPropertyName("daily")]
    public HistorySection? Daily { get; set; }

    /// <summary>Monthly points (5Y, <c>group=month</c>).</summary>
    [JsonPropertyName("monthly")]
    public HistorySection? Monthly { get; set; }
}
