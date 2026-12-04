using System.Diagnostics;
using System.Text.Json;
using xRate.Core.Helpers;
using xRate.Core.Services;

namespace xRate.Core.Settings;

/// <summary>
/// Lecture seule de settings.json v1 pour la création des préférences v2 (premier lancement).
/// Contrairement à <see cref="SettingsService.GetSettings"/> (EUR → USD dès que le fichier est illisible), distingue
/// « fichier lisible » de « fichier illisible » : un contenu vide, tronqué, <c>null</c> ou mal typé vient souvent
/// d'une écriture non atomique de l'ancienne extension (1.0.2, <c>FileMode.Create</c>) en cours. La lecture est
/// réessayée brièvement, puis le fichier est traité comme absent (null) : la migration prend alors les défauts
/// régionaux au lieu de présenter EUR → USD comme le choix de l'utilisateur.
/// Ne modifie jamais le fichier ; <see cref="SettingsService"/> reste inchangé pour ses autres appelants.
/// </summary>
internal static class LegacySettingsReader
{
    /// <summary>Nombre de lectures avant d'abandonner (fichier en cours d'écriture).</summary>
    internal const int DefaultMaxAttempts = 5;

    /// <summary>Attente de base entre deux lectures (multipliée par le numéro d'essai : 50, 100, 150, 200 ms).</summary>
    internal static readonly TimeSpan DefaultRetryDelay = TimeSpan.FromMilliseconds(50);

    /// <summary>Durée totale maximale des relectures (attentes comprises), mesurée depuis la première lecture.</summary>
    internal static readonly TimeSpan DefaultRetryBudget = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// Réglages v1 validés comme <see cref="SettingsService"/> (codes inconnus → EUR / USD), ou null si le fichier
    /// est absent, ne peut pas être lu (E/S : <see cref="AtomicFile.TryReadAllText"/> a déjà réessayé), ou reste
    /// non désérialisable après <see cref="DefaultMaxAttempts"/> lectures ou <see cref="DefaultRetryBudget"/>.
    /// </summary>
    public static UserSettings? TryRead(string path) => TryRead(path, DefaultMaxAttempts, DefaultRetryDelay);

    /// <summary><see cref="TryRead(string)"/> avec essais et attente explicites (tests unitaires).</summary>
    internal static UserSettings? TryRead(string path, int maxAttempts, TimeSpan retryDelay) =>
        TryRead(path, maxAttempts, retryDelay, DefaultRetryBudget, Thread.Sleep);

    /// <summary>
    /// <see cref="TryRead(string)"/> avec essais, attente, budget et fonction d'attente explicites : les tests passent
    /// un <paramref name="wait"/> qui compte les essais ou termine une écriture en cours, sans dormir.
    /// </summary>
    /// <param name="wait">Attente entre deux lectures (<see cref="Thread.Sleep(TimeSpan)"/> en production), bornée au budget restant.</param>
    /// <param name="clock">Mesure du budget ; null = <see cref="TimeProvider.System"/> (horodatage <see cref="Stopwatch"/>).</param>
    internal static UserSettings? TryRead(
        string path, int maxAttempts, TimeSpan retryDelay, TimeSpan retryBudget, Action<TimeSpan> wait, TimeProvider? clock = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentNullException.ThrowIfNull(wait);

        clock ??= TimeProvider.System;
        long start = clock.GetTimestamp();
        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            if (!File.Exists(path)) return null;

            // Échec d'E/S (verrou persistant, accès refusé, fichier supprimé) : AtomicFile a déjà réessayé, inutile d'attendre.
            if (!AtomicFile.TryReadAllText(path, out var json)) return null;

            if (TryParse(json, out var settings)) return settings;

            // Contenu non désérialisable (écriture non atomique en cours) : relecture, dans la limite du budget.
            if (attempt == maxAttempts) break;
            var remaining = retryBudget - clock.GetElapsedTime(start);
            if (remaining <= TimeSpan.Zero) break;
            var delay = retryDelay * attempt;
            wait(delay < remaining ? delay : remaining);
        }

        Debug.WriteLine($"LegacySettingsReader: '{path}' unreadable, treated as missing.");
        return null;
    }

    /// <summary>
    /// Vrai si <paramref name="json"/> est un objet de réglages v1 désérialisable (non null) ; les codes sont alors
    /// validés par <see cref="SettingsService.Validate"/>. Faux pour un contenu vide, tronqué, <c>null</c> ou mal typé.
    /// </summary>
    internal static bool TryParse(string json, out UserSettings settings)
    {
        settings = new UserSettings();
        UserSettings? loaded;
        try
        {
            loaded = JsonSerializer.Deserialize(json, SettingsJsonContext.Default.UserSettings);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or ArgumentException or InvalidOperationException)
        {
            return false;
        }

        if (loaded is null) return false;
        settings = SettingsService.Validate(loaded);
        return true;
    }
}
