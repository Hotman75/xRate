using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Currencies;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;
using xRate.Presentation.Launch;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Onboarding;

/// <summary>
/// Welcome (ContentDialog shown once): source currency, favorites, "stay in the notification area" option.
/// The choices are prefilled from the preferences (already derived from settings.json v1 or from the region) and are
/// applied only on <see cref="CompleteCommand"/>: the source through the board (immediate display), then source,
/// favorites, StayInTray and Onboarding.Completed in a single write. <see cref="SkipCommand"/> only writes
/// Onboarding.Completed. The picker reuses <see cref="CurrencyPickerViewModel"/> (source / favorite add).
/// Source and favorites left as prefilled are not written back: a preferences.json created by the Command Palette
/// extension before the first launch (favorites, fees) is adopted as is, and an edit the extension makes while the
/// dialog is open is never overwritten by the prefilled copy.
/// </summary>
public sealed partial class OnboardingViewModel : ObservableObject, IDisposable
{
    private readonly IPreferencesService _preferences;
    private readonly Func<Action<AppPreferences>, Task> _updatePreferences;
    private readonly IBoardController _board;
    private readonly ICurrencyCatalog _catalog;
    private readonly CurrencyCode _prefilledSource;
    private readonly CurrencyCode[] _prefilledFavorites;
    private readonly string[] _storedFavorites;
    private bool _disposed;

    /// <param name="preferences">Reads the initial choices.</param>
    /// <param name="updatePreferences">Only write point for the preferences (PreferencesUpdater.UpdateAsync on the app side).</param>
    /// <param name="board">Shared board: the new source is applied to it immediately.</param>
    /// <param name="catalog">Currency catalog (picker, names).</param>
    /// <param name="texts">Localized texts of the dialog.</param>
    public OnboardingViewModel(
        IPreferencesService preferences,
        Func<Action<AppPreferences>, Task> updatePreferences,
        IBoardController board,
        ICurrencyCatalog catalog,
        IAppTexts texts)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        ArgumentNullException.ThrowIfNull(updatePreferences);
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(texts);
        _preferences = preferences;
        _updatePreferences = updatePreferences;
        _board = board;
        _catalog = catalog;
        Texts = texts;

        var p = preferences.Current;
        _storedFavorites = [.. p.Favorites ?? []];
        Source = Resolve(p.SourceCurrency) ?? Resolve(board.State.Source.Value) ?? CreateUnknown(board.State.Source);
        Favorites = [];
        foreach (var code in p.Favorites ?? [])
        {
            if (Resolve(code) is { } info && info.Code != Source.Code && !Contains(info.Code) && Favorites.Count < AppPreferences.MaxFavorites)
            {
                Favorites.Add(info);
            }
        }
        Favorites.CollectionChanged += (_, _) => OnPropertyChanged(nameof(CanAddFavorite));
        StayInTray = p.StayInTray;
        _prefilledSource = Source.Code;
        _prefilledFavorites = [.. Favorites.Select(f => f.Code)];

        Picker = new CurrencyPickerViewModel(catalog);
        Picker.CurrencyChosen += OnCurrencyChosen;
    }

    /// <summary>Dialog texts (title, message, option, buttons).</summary>
    public IAppTexts Texts { get; }

    /// <summary>Devise source choisie.</summary>
    [ObservableProperty]
    public partial CurrencyInfo Source { get; private set; }

    /// <summary>Favorites chosen, in display order (never the source, no duplicate).</summary>
    public ObservableCollection<CurrencyInfo> Favorites { get; }

    /// <summary>"Keep xRate in the notification area".</summary>
    [ObservableProperty]
    public partial bool StayInTray { get; set; }

    /// <summary>Picker search and results.</summary>
    public CurrencyPickerViewModel Picker { get; }

    /// <summary>Effect of the choice in the picker.</summary>
    [ObservableProperty]
    public partial CurrencyPickerMode PickerMode { get; private set; }

    /// <summary>Picker open.</summary>
    [ObservableProperty]
    public partial bool IsPickerOpen { get; private set; }

    /// <summary>Still room for a favorite (<see cref="AppPreferences.MaxFavorites"/>).</summary>
    public bool CanAddFavorite => Favorites.Count < AppPreferences.MaxFavorites;

    /// <summary>Welcome finished (Complete or Skip): the dialog may close.</summary>
    [ObservableProperty]
    public partial bool IsFinished { get; private set; }

    /// <summary>Raised once, when the welcome is finished (after the write).</summary>
    public event EventHandler? Finished;

    /// <summary>
    /// Show the welcome? In demo: only for the <see cref="DemoScreen.Welcome"/> screen;
    /// otherwise: while Onboarding.Completed is false (including after a v1 upgrade).
    /// </summary>
    public static bool ShouldShow(AppPreferences preferences, LaunchOptions launchOptions)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        ArgumentNullException.ThrowIfNull(launchOptions);
        if (launchOptions.Demo) return launchOptions.Screen == DemoScreen.Welcome;
        return preferences.Onboarding is not { Completed: true };
    }

    /// <summary>Opens the picker to change the source.</summary>
    [RelayCommand]
    public void OpenSourcePicker() => OpenPicker(CurrencyPickerMode.ChangeSource, null);

    /// <summary>Opens the picker to add a favorite (source and present favorites hidden); nothing at the limit.</summary>
    [RelayCommand]
    public void OpenAddFavoritePicker()
    {
        if (!CanAddFavorite) return;
        OpenPicker(CurrencyPickerMode.AddFavorite, [Source.Code, .. Favorites.Select(f => f.Code)]);
    }

    /// <summary>Closes the picker without a choice.</summary>
    [RelayCommand]
    public void ClosePicker() => IsPickerOpen = false;

    /// <summary>
    /// Changes the source. If it was a favorite, it is replaced there by the old source
    /// (same rule as <see cref="FavoritesManager.SetSource"/>).
    /// </summary>
    public void SetSource(CurrencyInfo currency)
    {
        ArgumentNullException.ThrowIfNull(currency);
        if (currency.Code == Source.Code) return;

        int index = IndexOf(currency.Code);
        if (index >= 0) Favorites[index] = Source;
        Source = currency;
    }

    /// <summary>Adds a favorite at the end of the list; false if it is the source, a duplicate or the limit is reached.</summary>
    public bool AddFavorite(CurrencyInfo currency)
    {
        ArgumentNullException.ThrowIfNull(currency);
        if (currency.Code == Source.Code || Contains(currency.Code) || !CanAddFavorite) return false;
        Favorites.Add(currency);
        return true;
    }

    /// <summary>Removes a favorite; no effect if absent.</summary>
    [RelayCommand]
    public void RemoveFavorite(CurrencyInfo? currency)
    {
        if (currency is null) return;
        int index = IndexOf(currency.Code);
        if (index >= 0) Favorites.RemoveAt(index);
    }

    /// <summary>"Get started": applies the choices and marks the welcome as done.</summary>
    [RelayCommand]
    private async Task CompleteAsync()
    {
        if (IsFinished) return;
        IsPickerOpen = false;

        string source = Source.Code.Value;
        var favorites = Favorites.Select(f => f.Code.Value).ToList();
        bool stayInTray = StayInTray;
        bool choicesChanged = HasChangedChoices();
        string[] storedFavorites = _storedFavorites;

        // The board does not reread the source from the preferences: we give it to the board (which also writes it).
        // Only a source the user actually changed: a prefilled source left as is is never written back.
        if (Source.Code != _prefilledSource) SourceChange.Apply(_board, Source.Code);

        await WriteAndFinishAsync(p =>
        {
            // Unchanged choices: the stored source and favorites (possibly written by the extension) stay as they are,
            // except a stored list that needed cleaning (duplicates, unknown codes, the source among the favorites),
            // and only while nobody rewrote it since the dialog opened.
            if (choicesChanged)
            {
                p.SourceCurrency = source;
                WriteFavorites(p, favorites);
            }
            else if (!favorites.SequenceEqual(storedFavorites, StringComparer.Ordinal)
                && (p.Favorites ?? []).SequenceEqual(storedFavorites, StringComparer.Ordinal))
            {
                WriteFavorites(p, favorites);
            }
            p.StayInTray = stayInTray;
            p.Onboarding ??= new OnboardingState();
            p.Onboarding.Completed = true;
        });
    }

    /// <summary>Stores <paramref name="favorites"/>; the selected favorite stays when still present, else the first one.</summary>
    private static void WriteFavorites(AppPreferences p, List<string> favorites)
    {
        p.Favorites = favorites;
        if (p.SelectedFavorite is not { } selected || !favorites.Contains(selected, StringComparer.OrdinalIgnoreCase))
        {
            p.SelectedFavorite = favorites.FirstOrDefault();
        }
    }

    /// <summary>"Skip": changes nothing other than Onboarding.Completed.</summary>
    [RelayCommand]
    private async Task SkipAsync()
    {
        if (IsFinished) return;
        IsPickerOpen = false;
        await WriteAndFinishAsync(p =>
        {
            p.Onboarding ??= new OnboardingState();
            p.Onboarding.Completed = true;
        });
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Picker.CurrencyChosen -= OnCurrencyChosen;
    }

    private async Task WriteAndFinishAsync(Action<AppPreferences> mutate)
    {
        IsFinished = true;
        try
        {
            await _updatePreferences(mutate);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Write failed: the welcome closes anyway (it will be offered again at the next launch).
            System.Diagnostics.Debug.WriteLine($"OnboardingViewModel: unable to save: {ex.Message}");
        }
        Finished?.Invoke(this, EventArgs.Empty);
    }

    private void OpenPicker(CurrencyPickerMode mode, IEnumerable<CurrencyCode>? excluded)
    {
        PickerMode = mode;
        Picker.ResetAndExclude(excluded);
        IsPickerOpen = true;
    }

    private void OnCurrencyChosen(object? sender, CurrencyInfo currency)
    {
        if (!IsPickerOpen) return;
        if (PickerMode == CurrencyPickerMode.ChangeSource) SetSource(currency);
        else AddFavorite(currency);
        IsPickerOpen = false;
    }

    /// <summary>True when the source or the favorites (content or order) differ from what the dialog was prefilled with.</summary>
    private bool HasChangedChoices() =>
        Source.Code != _prefilledSource || !Favorites.Select(f => f.Code).SequenceEqual(_prefilledFavorites);

    private CurrencyInfo? Resolve(string? code) =>
        code is not null && _catalog.TryGet(code, out var info) ? info : null;

    /// <summary>Code missing from the catalog: shown by its code alone.</summary>
    private static CurrencyInfo CreateUnknown(CurrencyCode code) => new(code, code.Value, CurrencyKind.Fiat, null);

    private bool Contains(CurrencyCode code) => IndexOf(code) >= 0;

    private int IndexOf(CurrencyCode code)
    {
        for (int i = 0; i < Favorites.Count; i++)
        {
            if (Favorites[i].Code == code) return i;
        }
        return -1;
    }
}
