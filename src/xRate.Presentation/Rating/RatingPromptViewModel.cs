using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Rating;

/// <summary>
/// Rating prompt (InfoBar), shown only once: on an activation of the main window, never during
/// typing nor during the welcome, never in demo, when <see cref="RatingPolicy.ShouldPrompt"/> allows it.
/// Marked "requested" as soon as it is displayed (<see cref="RatingPolicy.MarkPrompted"/>), whatever happens next.
/// </summary>
public sealed partial class RatingPromptViewModel : ObservableObject
{
    private readonly IPreferencesService _preferences;
    private readonly Func<Action<AppPreferences>, Task> _updatePreferences;
    private readonly IStoreReview _storeReview;
    private readonly TimeProvider _time;
    private readonly bool _isDemo;
    private bool _shown;

    /// <param name="preferences">Reads the rating counters.</param>
    /// <param name="updatePreferences">Only write point for the preferences (PreferencesUpdater.UpdateAsync on the app side).</param>
    /// <param name="storeReview">Store rating prompt.</param>
    /// <param name="time">Clock (date of the request).</param>
    /// <param name="isDemo">Demo mode: never displayed.</param>
    /// <param name="texts">Localized texts of the InfoBar.</param>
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

    /// <summary>InfoBar texts (title, message, buttons).</summary>
    public IAppTexts Texts { get; }

    /// <summary>InfoBar displayed.</summary>
    [ObservableProperty]
    public partial bool IsOpen { get; private set; }

    /// <summary>Task of the last write started (tests, wait before closing).</summary>
    internal Task LastWrite { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// To call on every activation of the main window. Opens the prompt if it is due and if
    /// the user is neither typing (<paramref name="isEditing"/>) nor in the welcome
    /// (<paramref name="isWelcomeOpen"/>). Returns true if the prompt is (already) open.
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

    /// <summary>"Rate now": closes the InfoBar and opens the Store rating prompt.</summary>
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
            // Store unavailable (unpackaged version, offline): nothing more to display.
            System.Diagnostics.Debug.WriteLine($"RatingPromptViewModel: store review failed: {ex.Message}");
        }
    }

    /// <summary>"Later": closes the InfoBar (the prompt will not come back).</summary>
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
