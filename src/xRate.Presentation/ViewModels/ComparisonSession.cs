using xRate.Core.Settings;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Compare mode choices shared by the chart (<see cref="ChartViewModel"/>) and the favorites list
/// (<see cref="FavoritesViewModel"/>): <see cref="AppPreferences.IsChartCompare"/> and
/// <see cref="AppPreferences.ComparedFavorites"/>, with the rules of <see cref="ComparisonSelection"/>.
/// Writes go through the single preferences write point, which groups them (about 500 ms): until the write is done, the
/// value just chosen overrides the stored one, so the dot of a row and the chart chips follow the click at once.
/// A write only clears the override of the fields it wrote (generation per field). A failed write keeps the choice until
/// the next change of the stored values (<see cref="IPreferencesService.Changed"/>), which then wins.
/// <see cref="Changed"/> is raised on the caller's thread (UI) after each choice, and when such a choice is dropped; changes of the stored values arrive through <see cref="IPreferencesService.Changed"/>, which both
/// ViewModels already follow. UI thread only.
/// </summary>
public sealed class ComparisonSession
{
    private readonly IPreferencesService _preferences;
    private readonly Func<Action<AppPreferences>, Task>? _update;
    private readonly IUiDispatcher? _dispatcher;
    private bool? _compareOverride;
    private List<string>? _comparedOverride;
    private int _generation;
    // Generation of the latest write of each field: a write only clears the override of the fields it wrote, and only
    // when no later write of that field followed.
    private int _compareGeneration;
    private int _comparedGeneration;
    // Latest write of the field failed: the choice stays until the next stored-values change (IPreferencesService.Changed).
    private bool _compareFailed;
    private bool _comparedFailed;
    private bool _watchingStore;

    /// <param name="preferences">Stored values and their changes.</param>
    /// <param name="updatePreferences">Single preferences write point; null: read-only (choices unavailable).</param>
    public ComparisonSession(IPreferencesService preferences, Func<Action<AppPreferences>, Task>? updatePreferences)
        : this(preferences, updatePreferences, null)
    {
    }

    /// <param name="preferences">Stored values and their changes.</param>
    /// <param name="updatePreferences">Single preferences write point; null: read-only (choices unavailable).</param>
    /// <param name="dispatcher">
    /// UI thread, for the stored-values change that drops a choice not saved (<see cref="IPreferencesService.Changed"/>
    /// may be raised on another thread); null: handled on the thread of the notification.
    /// </param>
    public ComparisonSession(IPreferencesService preferences, Func<Action<AppPreferences>, Task>? updatePreferences, IUiDispatcher? dispatcher)
    {
        _preferences = preferences ?? throw new ArgumentNullException(nameof(preferences));
        _update = updatePreferences;
        _dispatcher = dispatcher;
    }

    /// <summary>Raised after a choice (optimistic value), on the caller's thread.</summary>
    public event EventHandler? Changed;

    /// <summary>Choices can be made (a write point was given).</summary>
    public bool CanWrite => _update is not null;

    /// <summary>Compare mode requested (the chart also needs two favorites to show it).</summary>
    public bool IsCompareRequested => _compareOverride ?? _preferences.Current.IsChartCompare;

    /// <summary>Stored compared favorites (resolve them with <see cref="ComparisonSelection.Resolve"/>).</summary>
    public IReadOnlyList<string> Compared => _comparedOverride ?? (IReadOnlyList<string>?)_preferences.Current.ComparedFavorites ?? [];

    /// <summary>Series shown for these favorites (display order) and this selection: selected first, then the compared ones.</summary>
    public IReadOnlyList<string> Resolve(IReadOnlyList<string> favorites, string? selected) =>
        ComparisonSelection.Resolve(favorites, selected, Compared);

    /// <summary>
    /// Turns Compare mode on or off. On the activation without compared favorites (only the selected series), the list is
    /// prefilled with the two favorites following the selection (<see cref="ComparisonSelection.Prefill"/>).
    /// False when read-only or unchanged.
    /// </summary>
    public async Task<bool> SetCompareAsync(bool enabled, IReadOnlyList<string> favorites, string? selected)
    {
        ArgumentNullException.ThrowIfNull(favorites);
        if (_update is null || enabled == IsCompareRequested) return false;

        List<string>? prefill = enabled && Resolve(favorites, selected).Count < 2
            ? ComparisonSelection.Prefill(favorites, selected)
            : null;
        if (prefill is { Count: 0 }) prefill = null;

        int generation = ++_generation;
        _compareOverride = enabled;
        _compareGeneration = generation;
        _compareFailed = false;
        if (prefill is not null)
        {
            _comparedOverride = prefill;
            _comparedGeneration = generation;
            _comparedFailed = false;
        }
        Changed?.Invoke(this, EventArgs.Empty);

        await WriteAsync(generation, writesCompare: true, writesCompared: prefill is not null, p =>
        {
            p.IsChartCompare = enabled;
            if (prefill is not null) p.ComparedFavorites = [.. prefill];
        });
        return true;
    }

    /// <summary>
    /// Click on the dot of <paramref name="code"/> (or a chip remove button): adds or removes it
    /// (<see cref="ComparisonSelection.Toggle"/>; the selected favorite is locked, at most
    /// <see cref="ComparisonSelection.MaxSeries"/> series). False when read-only or unchanged.
    /// </summary>
    public async Task<bool> ToggleAsync(IReadOnlyList<string> favorites, string? selected, string code)
    {
        ArgumentNullException.ThrowIfNull(favorites);
        if (_update is null || string.IsNullOrWhiteSpace(code)) return false;

        var before = Resolve(favorites, selected);
        List<string> next = ComparisonSelection.Toggle(favorites, selected, Compared, code);
        if (SameCodes(before, ComparisonSelection.Resolve(favorites, selected, next))) return false;

        int generation = ++_generation;
        _comparedOverride = next;
        _comparedGeneration = generation;
        _comparedFailed = false;
        Changed?.Invoke(this, EventArgs.Empty);

        await WriteAsync(generation, writesCompare: false, writesCompared: true, p => p.ComparedFavorites = [.. next]);
        return true;
    }

    private async Task WriteAsync(int generation, bool writesCompare, bool writesCompared, Action<AppPreferences> mutate)
    {
        bool compareIsLatest() => writesCompare && generation == _compareGeneration;
        bool comparedIsLatest() => writesCompared && generation == _comparedGeneration;
        try
        {
            await _update!(mutate);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Not saved: the choice stays until the stored values change again (a later write or another instance).
            if (compareIsLatest()) _compareFailed = true;
            if (comparedIsLatest()) _comparedFailed = true;
            if (_compareFailed || _comparedFailed) WatchStore();
            return;
        }

        // Written: the stored values now hold the choice, for the fields this write set (unless a later choice of
        // the same field is still pending).
        if (compareIsLatest()) _compareOverride = null;
        if (comparedIsLatest()) _comparedOverride = null;
    }

    /// <summary>Follows the next change of the stored values, which replaces the choices that could not be saved.</summary>
    private void WatchStore()
    {
        if (_watchingStore) return;
        _watchingStore = true;
        _preferences.Changed += OnStoreChanged;
    }

    private void OnStoreChanged(object? sender, EventArgs e)
    {
        _preferences.Changed -= OnStoreChanged;
        if (_dispatcher is { HasThreadAccess: false } dispatcher)
        {
            if (!dispatcher.Post(DropUnsavedChoices)) _watchingStore = false;
            return;
        }
        DropUnsavedChoices();
    }

    private void DropUnsavedChoices()
    {
        _watchingStore = false;
        bool cleared = false;
        if (_compareFailed)
        {
            _compareFailed = false;
            _compareOverride = null;
            cleared = true;
        }
        if (_comparedFailed)
        {
            _comparedFailed = false;
            _comparedOverride = null;
            cleared = true;
        }
        // The ViewModels may have handled the same notification before this one: they read the session again.
        if (cleared) Changed?.Invoke(this, EventArgs.Empty);
    }

    private static bool SameCodes(IReadOnlyList<string> a, IReadOnlyList<string> b)
    {
        if (a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++)
        {
            if (!string.Equals(a[i], b[i], StringComparison.OrdinalIgnoreCase)) return false;
        }
        return true;
    }
}
