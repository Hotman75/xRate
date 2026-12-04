using xRate.Core.Settings;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Compare mode choices shared by the chart (<see cref="ChartViewModel"/>) and the favorites list
/// (<see cref="FavoritesViewModel"/>), docs/v2/RETOURS-TESTS.md §1.2: <see cref="AppPreferences.IsChartCompare"/>,
/// <see cref="AppPreferences.CompareSelection"/> (favorites left on; null = no explicit choice) and the temporary
/// currencies turned off during the session (kept in memory only), with the rules of <see cref="ComparisonSelection"/>.
/// Writes go through the single preferences write point, which groups them (about 500 ms): until the write is done, the
/// value just chosen overrides the stored one, so the chips and the dots of the rows follow the click at once.
/// A write only clears the override of the fields it wrote (generation per field). A failed write keeps the choice until
/// the next change of the stored values (<see cref="IPreferencesService.Changed"/>), which then wins.
/// <see cref="Changed"/> is raised on the caller's thread (UI) after each choice, and when such a choice is dropped;
/// changes of the stored values arrive through <see cref="IPreferencesService.Changed"/>, which both ViewModels already
/// follow. UI thread only.
/// </summary>
public sealed class ComparisonSession
{
    private readonly IPreferencesService _preferences;
    private readonly Func<Action<AppPreferences>, Task>? _update;
    private readonly IUiDispatcher? _dispatcher;
    private bool? _compareOverride;
    // Optimistic Compare selection: null is a valid value (no explicit choice), hence the separate flag.
    private bool _hasSelectionOverride;
    private List<string>? _selectionOverride;
    private int _generation;
    // Generation of the latest write of each field: a write only clears the override of the fields it wrote, and only
    // when no later write of that field followed.
    private int _compareGeneration;
    private int _selectionGeneration;
    // Latest write of the field failed: the choice stays until the next stored-values change (IPreferencesService.Changed).
    private bool _compareFailed;
    private bool _selectionFailed;
    private bool _watchingStore;
    // Session only, never persisted.
    private List<string> _temporariesOff = [];
    private IReadOnlyList<CompareCandidate>? _lastDisplayed;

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

    /// <summary>Compare mode requested (the chart also needs two currencies shown to display it).</summary>
    public bool IsCompareRequested => _compareOverride ?? _preferences.Current.IsChartCompare;

    /// <summary>Favorites left on (optimistic value, else stored); null = no explicit choice.</summary>
    public IReadOnlyList<string>? Selection => _hasSelectionOverride ? _selectionOverride : _preferences.Current.CompareSelection;

    /// <summary>Temporary currencies turned off during the session.</summary>
    public IReadOnlyCollection<string> TemporariesOff => _temporariesOff;

    /// <summary>Current choices (snapshot).</summary>
    public ComparisonChoice Choice => new(Selection is { } selection ? [.. selection] : null, [.. _temporariesOff]);

    /// <summary>Active curves among <paramref name="displayed"/> (list order, at most <see cref="ComparisonSelection.MaxSeries"/>).</summary>
    public IReadOnlyList<string> Resolve(IReadOnlyList<CompareCandidate> displayed) =>
        ComparisonSelection.Resolve(displayed, Choice);

    /// <summary>Turns Compare mode on or off (no preselection: the curves follow the list). False when read-only or unchanged.</summary>
    public async Task<bool> SetCompareAsync(bool enabled)
    {
        if (_update is null || enabled == IsCompareRequested) return false;

        int generation = ++_generation;
        _compareOverride = enabled;
        _compareGeneration = generation;
        _compareFailed = false;
        Changed?.Invoke(this, EventArgs.Empty);

        await WriteAsync(generation, writesCompare: true, writesSelection: false, p => p.IsChartCompare = enabled);
        return true;
    }

    /// <summary>
    /// Click on the chip of <paramref name="code"/> (<see cref="ComparisonSelection.Toggle"/>): a favorite changes the
    /// stored selection, a temporary currency only the session. False when read-only, refused (last curve, fifth curve,
    /// code not shown) or without visible change.
    /// </summary>
    public async Task<bool> ToggleAsync(IReadOnlyList<CompareCandidate> displayed, string code)
    {
        ArgumentNullException.ThrowIfNull(displayed);
        if (_update is null || string.IsNullOrWhiteSpace(code)) return false;

        ComparisonChoice choice = Choice;
        ComparisonChoice? next = ComparisonSelection.Toggle(displayed, choice, code);
        if (next is null) return false;
        if (SameCodes(ComparisonSelection.Resolve(displayed, choice), ComparisonSelection.Resolve(displayed, next))) return false;

        _temporariesOff = [.. next.TemporariesOff];
        if (SameSelection(choice.Favorites, next.Favorites))
        {
            Changed?.Invoke(this, EventArgs.Empty);
            return true;
        }

        await WriteSelectionAsync(next.Favorites);
        return true;
    }

    /// <summary>
    /// Follows a change of the list (<see cref="ComparisonSelection.Reconcile"/>): a temporary currency that was active
    /// and became a favorite joins the explicit selection (written), codes no longer shown leave the temporary currencies
    /// turned off. After a source swap, the old source takes the place of the favorite that became the source in the
    /// explicit selection (<see cref="CompareSourceSwap"/>, in memory only: the swap already wrote it).
    /// Call before <see cref="Resolve"/> on each change of the board; nothing happens for the same list.
    /// </summary>
    public void Reconcile(IReadOnlyList<CompareCandidate> displayed)
    {
        ArgumentNullException.ThrowIfNull(displayed);
        IReadOnlyList<CompareCandidate>? previous = _lastDisplayed;
        _lastDisplayed = [.. displayed];
        if (previous is null) return;

        ComparisonChoice choice = Choice;
        // Source swap: the old source takes the place of the favorite in the choice, as FavoritesManager.SetSource
        // already does in the file (written with the swap); mirrored in memory until the stored values follow.
        bool swapped = choice.Favorites is { } chosen
            && CompareSourceSwap.Substitute(previous, displayed, chosen) is { } substituted
            && ApplyStoredSelection(substituted);
        if (swapped) choice = Choice;

        ComparisonChoice next = ComparisonSelection.Reconcile(previous, displayed, choice);
        if (ReferenceEquals(next, choice))
        {
            if (swapped) Changed?.Invoke(this, EventArgs.Empty);
            return;
        }

        _temporariesOff = [.. next.TemporariesOff];
        if (_update is not null && !SameSelection(choice.Favorites, next.Favorites)) _ = WriteSelectionInBackgroundAsync(next.Favorites);
        else if (swapped) Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Selection already written by another write (the source swap): shown at once without writing it again, until the
    /// next change of the stored values, which then holds it. False when unchanged.
    /// </summary>
    private bool ApplyStoredSelection(IReadOnlyList<string> selection)
    {
        if (SameSelection(Selection, selection)) return false;
        _selectionOverride = [.. selection];
        _hasSelectionOverride = true;
        // A pending write of an older selection must not clear this one when it ends.
        _selectionGeneration = ++_generation;
        _selectionFailed = true;
        WatchStore();
        return true;
    }

    /// <summary>Selection write nobody awaits: any failure is logged, never left as an unobserved task exception.</summary>
    private async Task WriteSelectionInBackgroundAsync(IReadOnlyList<string>? selection)
    {
        try
        {
            await WriteSelectionAsync(selection);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"ComparisonSession: Compare selection not saved: {ex.Message}");
        }
    }

    private async Task WriteSelectionAsync(IReadOnlyList<string>? selection)
    {
        List<string>? value = selection is null ? null : [.. selection];
        int generation = ++_generation;
        _selectionOverride = value;
        _hasSelectionOverride = true;
        _selectionGeneration = generation;
        _selectionFailed = false;
        Changed?.Invoke(this, EventArgs.Empty);

        await WriteAsync(generation, writesCompare: false, writesSelection: true,
            p => p.CompareSelection = value is null ? null : [.. value]);
    }

    private async Task WriteAsync(int generation, bool writesCompare, bool writesSelection, Action<AppPreferences> mutate)
    {
        bool compareIsLatest() => writesCompare && generation == _compareGeneration;
        bool selectionIsLatest() => writesSelection && generation == _selectionGeneration;
        try
        {
            await _update!(mutate);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Not saved: the choice stays until the stored values change again (a later write or another instance).
            if (compareIsLatest()) _compareFailed = true;
            if (selectionIsLatest()) _selectionFailed = true;
            if (_compareFailed || _selectionFailed) WatchStore();
            return;
        }

        // Written: the stored values now hold the choice, for the fields this write set (unless a later choice of
        // the same field is still pending).
        if (compareIsLatest()) _compareOverride = null;
        if (selectionIsLatest())
        {
            _hasSelectionOverride = false;
            _selectionOverride = null;
        }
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
        if (_selectionFailed)
        {
            _selectionFailed = false;
            _hasSelectionOverride = false;
            _selectionOverride = null;
            cleared = true;
        }
        // The ViewModels may have handled the same notification before this one: they read the session again.
        if (cleared) Changed?.Invoke(this, EventArgs.Empty);
    }

    private static bool SameSelection(IReadOnlyList<string>? a, IReadOnlyList<string>? b)
    {
        if (a is null || b is null) return a is null && b is null;
        return SameCodes(a, b);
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
