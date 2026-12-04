using System.Text.Json.Serialization;

namespace xRate.Core.Tests.Cohabitation;

/// <summary>settings.json as read and written by v1 (defc04d): two fields, EUR / USD defaults, no validation.</summary>
internal sealed class V1UserSettings
{
    public string DefaultFrom { get; set; } = "EUR";
    public string DefaultTo { get; set; } = "USD";
}

/// <summary>rates_all.json of the 1.0.2 extension (defc04d): LastUpdate (local time) and Rates.</summary>
internal sealed class V1GlobalCache
{
    public DateTime LastUpdate { get; set; }
    public Dictionary<string, double> Rates { get; set; } = new();
}

/// <summary>rates_all.json of v1.1 / app 1.2: adds RatesDate (no Source).</summary>
internal sealed class V11GlobalCache
{
    public DateTime LastUpdate { get; set; }
    public DateOnly? RatesDate { get; set; }
    public Dictionary<string, double> Rates { get; set; } = new();
}

/// <summary>
/// Options equivalent to v1 for settings.json: default read, <c>WriteIndented</c> write
/// (v1 used reflection; here, source generation, same output).
/// </summary>
[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(V1UserSettings))]
internal sealed partial class V1SettingsJsonContext : JsonSerializerContext
{
}

/// <summary>v1 options for rates_all.json (default <c>CurrencyContext</c>: compact).</summary>
[JsonSerializable(typeof(V1GlobalCache))]
[JsonSerializable(typeof(V11GlobalCache))]
internal sealed partial class V1CacheJsonContext : JsonSerializerContext
{
}
