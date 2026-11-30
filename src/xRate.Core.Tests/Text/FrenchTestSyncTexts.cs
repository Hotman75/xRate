using xRate.Core.Text;

namespace xRate.Core.Tests.Text;

/// <summary>Textes français de test (vérifie que les formateurs passent bien par ISyncTexts).</summary>
internal sealed class FrenchTestSyncTexts : ISyncTexts
{
    public static FrenchTestSyncTexts Instance { get; } = new();

    public string JustNow => "à l'instant";
    public string MinutesAgo(int minutes) => $"il y a {minutes} min";
    public string HoursAgo(int hours) => $"il y a {hours} h";
    public string OnDateAt(string dateText, string timeText) => $"le {dateText} à {timeText}";
    public string RatesFrom(string dateText) => $"Taux du {dateText}";
    public string Synced(string relative, bool capitalized) => $"{(capitalized ? "Synchronisé" : "synchronisé")} {relative}";
    public string LastSync(string relative, bool capitalized) => $"{(capitalized ? "Dernière synchro" : "dernière synchro")} {relative}";
    public string LastSyncUnknown => "Dernière synchro inconnue";
    public string Syncing => "Synchronisation…";
    public string NoRatesOffline => "Aucun taux hors ligne";
    public string Offline => "Hors ligne";
    public string UpdateFailed => "Échec de la mise à jour";
    public string Separator => " · ";
}
