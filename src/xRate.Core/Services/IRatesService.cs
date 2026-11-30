using xRate.Core.Models;

namespace xRate.Core.Services;

/// <summary>
/// Membres publics d'instance de <see cref="CurrencyService"/>, pour pouvoir le remplacer
/// dans les tests (ViewModels de xRate.Presentation). Voir <see cref="CurrencyService"/>
/// pour le contrat détaillé de chaque membre.
/// </summary>
public interface IRatesService
{
    /// <summary>
    /// Levé quand la synchro démarre, se termine ou change d'état. Peut être levé depuis
    /// n'importe quel thread : l'UI doit repasser sur son thread avant de se mettre à jour.
    /// </summary>
    event EventHandler? SyncStateChanged;

    /// <summary>Résultat de la dernière tentative de contact de l'API.</summary>
    SyncStatus LastSyncStatus { get; }

    /// <summary>Date (UTC) de la dernière synchro du cache partagé ; null si jamais synchronisé.</summary>
    DateTime? LastSyncUtc { get; }

    /// <summary>Date de publication des taux du cache partagé ; null si inconnue.</summary>
    DateOnly? RatesDate { get; }

    /// <summary>Source des taux du cache partagé.</summary>
    string RatesSource { get; }

    /// <summary>True pendant un rafraîchissement du cache global.</summary>
    bool IsSyncing { get; }

    /// <summary>Rafraîchit le cache global sans tenir compte de sa fraîcheur.</summary>
    Task<SyncStatus> ForceRefreshAsync(CancellationToken ct = default);

    /// <summary>Conversion (réseau si le cache n'est pas frais).</summary>
    Task<ConversionResult?> GetConversionAsync(string from, string to);

    /// <summary>Conversion depuis le cache uniquement (aucun appel réseau).</summary>
    ConversionResult? GetCachedConversion(string from, string to);

    /// <summary>Taux croisés 1 <paramref name="from"/> = taux × devise, depuis le cache partagé.</summary>
    IReadOnlyDictionary<string, double> GetCachedRates(string from, IReadOnlyCollection<string> quotes);
}
