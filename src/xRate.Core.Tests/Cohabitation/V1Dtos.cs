using System.Text.Json.Serialization;

namespace xRate.Core.Tests.Cohabitation;

/// <summary>settings.json tel que lu et écrit par la v1 (defc04d) : deux champs, défauts EUR / USD, aucune validation.</summary>
internal sealed class V1UserSettings
{
    public string DefaultFrom { get; set; } = "EUR";
    public string DefaultTo { get; set; } = "USD";
}

/// <summary>rates_all.json de l'extension 1.0.2 (defc04d) : LastUpdate (heure locale) et Rates.</summary>
internal sealed class V1GlobalCache
{
    public DateTime LastUpdate { get; set; }
    public Dictionary<string, double> Rates { get; set; } = new();
}

/// <summary>rates_all.json de la v1.1 / app 1.2 : ajoute RatesDate (pas de Source).</summary>
internal sealed class V11GlobalCache
{
    public DateTime LastUpdate { get; set; }
    public DateOnly? RatesDate { get; set; }
    public Dictionary<string, double> Rates { get; set; } = new();
}

/// <summary>
/// Options équivalentes à la v1 pour settings.json : lecture par défaut, écriture <c>WriteIndented</c>
/// (la v1 utilisait la réflexion ; ici, génération de source, même sortie).
/// </summary>
[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(V1UserSettings))]
internal sealed partial class V1SettingsJsonContext : JsonSerializerContext
{
}

/// <summary>Options de la v1 pour rates_all.json (<c>CurrencyContext</c> par défaut : compact).</summary>
[JsonSerializable(typeof(V1GlobalCache))]
[JsonSerializable(typeof(V11GlobalCache))]
internal sealed partial class V1CacheJsonContext : JsonSerializerContext
{
}
