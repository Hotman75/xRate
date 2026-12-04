using System.Text.Json.Serialization;

namespace xRate.Core.Rates;

/// <summary>Frankfurter error body: <c>{"status": 422, "message": "invalid currency: ZZZ"}</c>.</summary>
internal sealed class FrankfurterErrorDto
{
    [JsonPropertyName("status")]
    public int Status { get; set; }

    [JsonPropertyName("message")]
    public string? Message { get; set; }
}
