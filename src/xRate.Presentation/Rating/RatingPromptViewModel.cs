using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Rating;

/// <summary>
/// Demande de note (InfoBar), montée une seule fois : à une activation de la fenêtre principale, jamais pendant
/// une saisie ni pendant l'accueil, jamais en démo, quand <see cref="RatingPolicy.ShouldPrompt"/> l'autorise.
/// Marquée « demandée » dès l'affichage (<see cref="RatingPolicy.MarkPrompted"/>), quelle que soit la suite.
/// </summary>
public sealed partial class RatingPromptViewModel : ObservableObject
{
    private readonly IPreferencesService _preferences;
    private readonly Func<Action<AppPreferences>, Task> _updatePreferences;
    private readonly IStoreReview _storeReview;
    private readonly TimeProvider _time;
    private readonly bool _isDemo;
    private bool _shown;

    /// <param name="preferences">Lecture des compteurs de la note.</param>
    /// <param name="updatePreferences">Seul point d'écriture des préférences (PreferencesUpdater.UpdateAsync côté app).</param>
    /// <param name="storeReview">Demande de note du Store.</param>
    /// <param name="time">Horloge (date de la demande).</param>
    /// <param name="isDemo">Mode démo : jamais affichée.</param>
    /// <param name="texts">Textes localisés de l'InfoBar.</param>
    public RatingPromptViewModel(
        IPreferencesService preferences,
        Func<Action<AppPreferences>, Task> updatePreferences,
        IStoreReview storeReview,
        TimeProvider time,
        bool isDemo,
        IAppTexts texts)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        ArgumentNullException.ThrowIfNull(updatePreferences);
        ArgumentNullException.ThrowIfNull(storeReview);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(texts);
        _preferences = preferences;
        _updatePreferences = updatePreferences;
        _storeReview = storeReview;
        _time = time;
        _isDemo = isDemo;
        Texts = texts;
    }

    /// <summary>Textes de l'InfoBar (titre, message, boutons).</summary>
    public IAppTexts Texts { get; }

    /// <summary>InfoBar affichée.</summary>
    [ObservableProperty]
    public partial bool IsOpen { get; private set; }

    /// <summary>Tâche de la dernière écriture lancée (tests, attente avant fermeture).</summary>
    internal Task LastWrite { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// À appeler à chaque activation de la fenêtre principale. Ouvre la demande si elle est due et si
    /// l'utilisateur n'est ni en train de saisir (<paramref name="isEditing"/>) ni dans l'accueil
    /// (<paramref name="isWelcomeOpen"/>). Renvoie true si la demande est (déjà) ouverte.
    /// </summary>
    public bool TryShowOnActivation(bool isEditing, bool isWelcomeOpen)
    {
        if (IsOpen) return true;
        if (_shown || _isDemo || isEditing || isWelcomeOpen) return false;

        var state = _preferences.Current.Rating ?? new RatingState();
        if (!new RatingPolicy(state).ShouldPrompt(_isDemo)) return false;

        _shown = true;
        IsOpen = true;
        var nowUtc = _time.GetUtcNow().UtcDateTime;
        LastWrite = WriteAsync(p =>
        {
            p.Rating ??= new RatingState();
            new RatingPolicy(p.Rating).MarkPrompted(nowUtc);
        });
        return true;
    }

    /// <summary>« Rate now » : ferme l'InfoBar et ouvre la demande de note du Store.</summary>
    [RelayCommand]
    private async Task RateNowAsync()
    {
        IsOpen = false;
        try
        {
            await _storeReview.RequestAsync();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Store indisponible (version non empaquetée, hors ligne) : rien à afficher de plus.
            System.Diagnostics.Debug.WriteLine($"RatingPromptViewModel: store review failed: {ex.Message}");
        }
    }

    /// <summary>« Later » : ferme l'InfoBar (la demande ne reviendra pas).</summary>
    [RelayCommand]
    private void Later() => IsOpen = false;

    private async Task WriteAsync(Action<AppPreferences> mutate)
    {
        try
        {
            await _updatePreferences(mutate);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ObjectDisposedException)
        {
            System.Diagnostics.Debug.WriteLine($"RatingPromptViewModel: unable to save: {ex.Message}");
        }
    }
}
