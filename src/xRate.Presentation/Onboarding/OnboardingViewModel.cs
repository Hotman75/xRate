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
/// Accueil (ContentDialog montré une fois) : devise source, favorites, option « rester dans la zone de notification ».
/// Les choix sont préremplis depuis les préférences (déjà déduites de settings.json v1 ou de la région) et ne sont
/// appliqués qu'à <see cref="CompleteCommand"/> : la source via le tableau (affichage immédiat), puis source,
/// favorites, StayInTray et Onboarding.Completed en une seule écriture. <see cref="SkipCommand"/> n'écrit que
/// Onboarding.Completed. Le sélecteur réutilise <see cref="CurrencyPickerViewModel"/> (source / ajout de favorite).
/// </summary>
public sealed partial class OnboardingViewModel : ObservableObject, IDisposable
{
    private readonly IPreferencesService _preferences;
    private readonly Func<Action<AppPreferences>, Task> _updatePreferences;
    private readonly IBoardController _board;
    private readonly ICurrencyCatalog _catalog;
    private bool _disposed;

    /// <param name="preferences">Lecture des choix initiaux.</param>
    /// <param name="updatePreferences">Seul point d'écriture des préférences (PreferencesUpdater.UpdateAsync côté app).</param>
    /// <param name="board">Tableau partagé : la nouvelle source y est appliquée tout de suite.</param>
    /// <param name="catalog">Catalogue des devises (sélecteur, noms).</param>
    /// <param name="texts">Textes localisés du dialogue.</param>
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

        Picker = new CurrencyPickerViewModel(catalog);
        Picker.CurrencyChosen += OnCurrencyChosen;
    }

    /// <summary>Textes du dialogue (titre, message, option, boutons).</summary>
    public IAppTexts Texts { get; }

    /// <summary>Devise source choisie.</summary>
    [ObservableProperty]
    public partial CurrencyInfo Source { get; private set; }

    /// <summary>Favorites choisies, dans l'ordre d'affichage (jamais la source, sans doublon).</summary>
    public ObservableCollection<CurrencyInfo> Favorites { get; }

    /// <summary>« Keep xRate in the notification area ».</summary>
    [ObservableProperty]
    public partial bool StayInTray { get; set; }

    /// <summary>Recherche et résultats du sélecteur.</summary>
    public CurrencyPickerViewModel Picker { get; }

    /// <summary>Effet du choix dans le sélecteur.</summary>
    [ObservableProperty]
    public partial CurrencyPickerMode PickerMode { get; private set; }

    /// <summary>Sélecteur ouvert.</summary>
    [ObservableProperty]
    public partial bool IsPickerOpen { get; private set; }

    /// <summary>Encore de la place pour une favorite (<see cref="AppPreferences.MaxFavorites"/>).</summary>
    public bool CanAddFavorite => Favorites.Count < AppPreferences.MaxFavorites;

    /// <summary>Accueil terminé (Complete ou Skip) : le dialogue peut se fermer.</summary>
    [ObservableProperty]
    public partial bool IsFinished { get; private set; }

    /// <summary>Levé une fois, quand l'accueil est terminé (après l'écriture).</summary>
    public event EventHandler? Finished;

    /// <summary>
    /// Afficher l'accueil ? En démo : seulement pour l'écran <see cref="DemoScreen.Welcome"/> ;
    /// sinon : tant que Onboarding.Completed est faux (y compris après une mise à niveau v1).
    /// </summary>
    public static bool ShouldShow(AppPreferences preferences, LaunchOptions launchOptions)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        ArgumentNullException.ThrowIfNull(launchOptions);
        if (launchOptions.Demo) return launchOptions.Screen == DemoScreen.Welcome;
        return preferences.Onboarding is not { Completed: true };
    }

    /// <summary>Ouvre le sélecteur pour changer la source.</summary>
    [RelayCommand]
    public void OpenSourcePicker() => OpenPicker(CurrencyPickerMode.ChangeSource, null);

    /// <summary>Ouvre le sélecteur pour ajouter une favorite (source et favorites présentes masquées) ; rien à la limite.</summary>
    [RelayCommand]
    public void OpenAddFavoritePicker()
    {
        if (!CanAddFavorite) return;
        OpenPicker(CurrencyPickerMode.AddFavorite, [Source.Code, .. Favorites.Select(f => f.Code)]);
    }

    /// <summary>Ferme le sélecteur sans choix.</summary>
    [RelayCommand]
    public void ClosePicker() => IsPickerOpen = false;

    /// <summary>
    /// Change la source. Si c'était une favorite, elle y est remplacée par l'ancienne source
    /// (même règle que <see cref="FavoritesManager.SetSource"/>).
    /// </summary>
    public void SetSource(CurrencyInfo currency)
    {
        ArgumentNullException.ThrowIfNull(currency);
        if (currency.Code == Source.Code) return;

        int index = IndexOf(currency.Code);
        if (index >= 0) Favorites[index] = Source;
        Source = currency;
    }

    /// <summary>Ajoute une favorite en fin de liste ; false si c'est la source, un doublon ou si la limite est atteinte.</summary>
    public bool AddFavorite(CurrencyInfo currency)
    {
        ArgumentNullException.ThrowIfNull(currency);
        if (currency.Code == Source.Code || Contains(currency.Code) || !CanAddFavorite) return false;
        Favorites.Add(currency);
        return true;
    }

    /// <summary>Retire une favorite ; sans effet si absente.</summary>
    [RelayCommand]
    public void RemoveFavorite(CurrencyInfo? currency)
    {
        if (currency is null) return;
        int index = IndexOf(currency.Code);
        if (index >= 0) Favorites.RemoveAt(index);
    }

    /// <summary>« Get started » : applique les choix et marque l'accueil comme fait.</summary>
    [RelayCommand]
    private async Task CompleteAsync()
    {
        if (IsFinished) return;
        IsPickerOpen = false;

        string source = Source.Code.Value;
        var favorites = Favorites.Select(f => f.Code.Value).ToList();
        bool stayInTray = StayInTray;

        // Le tableau ne relit pas la source dans les préférences : on la lui donne (il l'écrit aussi).
        SourceChange.Apply(_board, Source.Code);

        await WriteAndFinishAsync(p =>
        {
            p.SourceCurrency = source;
            p.Favorites = favorites;
            if (p.SelectedFavorite is not { } selected || !favorites.Contains(selected, StringComparer.OrdinalIgnoreCase))
            {
                p.SelectedFavorite = favorites.FirstOrDefault();
            }
            p.StayInTray = stayInTray;
            p.Onboarding ??= new OnboardingState();
            p.Onboarding.Completed = true;
        });
    }

    /// <summary>« Skip » : ne change rien d'autre que Onboarding.Completed.</summary>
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
            // Écriture impossible : l'accueil se ferme quand même (il sera reproposé au prochain lancement).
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

    private CurrencyInfo? Resolve(string? code) =>
        code is not null && _catalog.TryGet(code, out var info) ? info : null;

    /// <summary>Code absent du catalogue : affiché par son code seul.</summary>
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
