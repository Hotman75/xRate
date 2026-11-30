using System.Text.Json.Serialization;

namespace xRate.Core.History;

/// <summary>One point of a cached series (history/*.json).</summary>
internal sealed class HistoryPointDto
{
    [JsonPropertyName("d")]
    public DateOnly Date { get; set; }

    [JsonPropertyName("r")]
    public double Rate { get; set; }
}
