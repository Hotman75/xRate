using CommunityToolkit.Mvvm.ComponentModel;
using xRate.Core.Currencies;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Session du sélecteur de devises (Flyout) au-dessus de <see cref="CurrencyPickerViewModel"/> :
/// mode « changer la source » (carte source) ou « ajouter une devise » (Add currency).
/// En mode ajout, la source, les favorites et les devises temporaires déjà présentes sont masquées (D10).
/// Retours 2.0 §1.3 : en mode ajout, choisir une devise l'affiche en temporaire (<see cref="IBoardController.ShowTemporary"/>) ;
/// l'étoile d'une ligne (<see cref="CurrencyPickerViewModel.FavoriteRequested"/>) l'ajoute aux favorites
/// (<see cref="IBoardController.AddFavorite"/>). À une limite, <see cref="Message"/> l'explique (annoncé) et le sélecteur reste ouvert.
/// En mode source, le choix est transmis à <see cref="IBoardController.SetSource"/>.
/// </summary>
public sealed partial class CurrencyPickerSession : ObservableObject, IDisposable
{
    private readonly IBoardController _board;
    private readonly IAnnouncer _announcer;
    private readonly IAppTexts _texts;
    private bool _disposed;

    /// <param name="picker">Recherche et filtres (réinitialisés à chaque ouverture).</param>
    /// <param name="board">Tableau : source, favorites, devises temporaires.</param>
    /// <param name="announcer">Annonce du message de limite au lecteur d'écran.</param>
    /// <param name="texts">Textes localisés (messages de limite).</param>
    public CurrencyPickerSession(CurrencyPickerViewModel picker, IBoardController board, IAnnouncer announcer, IAppTexts texts)
    {
        ArgumentNullException.ThrowIfNull(picker);
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(texts);
        Picker = picker;
        _board = board;
        _announcer = announcer;
        _texts = texts;

        Picker.CurrencyChosen += OnCurrencyChosen;
        Picker.FavoriteRequested += OnFavoriteRequested;
        _board.StateChanged += OnBoardStateChanged;
    }

    /// <summary>Recherche, filtres et résultats affichés.</summary>
    public CurrencyPickerViewModel Picker { get; }

    /// <summary>Effet du choix d'une devise.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAddMode))]
    public partial CurrencyPickerMode Mode { get; private set; }

    /// <summary>Sélecteur ouvert.</summary>
    [ObservableProperty]
    public partial bool IsOpen { get; private set; }

    /// <summary>Message à afficher dans le sélecteur (limite de favorites ou de devises temporaires atteinte) ; null sinon.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string? Message { get; private set; }

    /// <summary>Mode « ajouter une devise ».</summary>
    public bool IsAddMode => Mode == CurrencyPickerMode.AddFavorite;

    /// <summary>Un message est affiché.</summary>
    public bool HasMessage => Message is not null;

    /// <summary>La liste des favorites est pleine (devises temporaires non comptées).</summary>
    public bool IsFavoritesLimitReached => _board.State.FavoriteCount >= AppPreferences.MaxFavorites;

    /// <summary>Favorites et devises temporaires pleines : plus rien ne peut être ajouté (Add currency désactivable).</summary>
    public bool IsAddLimitReached =>
        IsFavoritesLimitReached && _board.State.TemporaryCount >= TemporaryList.MaxTemporaries;

    /// <summary>Levé à la fermeture (choix appliqué ou <see cref="Close"/>) : la vue ferme le Flyout et rend le focus.</summary>
    public event EventHandler? Closed;

    /// <summary>Ouvre le sélecteur pour changer la devise source (toutes les devises proposées).</summary>
    public void OpenForSource()
    {
        if (_disposed) return;
        Open(CurrencyPickerMode.ChangeSource, excluded: null);
    }

    /// <summary>
    /// Ouvre le sélecteur pour ajouter une devise (source, favorites et temporaires présentes masquées).
    /// Renvoie false si plus rien ne peut être ajouté (<see cref="IsAddLimitReached"/>) : le sélecteur s'ouvre quand
    /// même avec <see cref="Message"/>, annoncé.
    /// </summary>
    public bool OpenForAdd()
    {
        if (_disposed) return false;
        Open(CurrencyPickerMode.AddFavorite, CurrentExclusions());
        if (!IsAddLimitReached) return true;

        ShowMessage(_texts.FavoritesLimitReached(AppPreferences.MaxFavorites));
        return false;
    }

    /// <summary>Ferme le sélecteur sans rien changer (Échap, clic à l'extérieur).</summary>
    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        Message = null;
        Picker.ShowFavoriteAction = false;
        if (Picker.Excluded.Count > 0) Picker.SetExcluded(null);
        Closed?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Picker.CurrencyChosen -= OnCurrencyChosen;
        Picker.FavoriteRequested -= OnFavoriteRequested;
        _board.StateChanged -= OnBoardStateChanged;
    }

    /// <summary>Recherche et filtre effacés, exclusions appliquées : un seul calcul des résultats.</summary>
    private void Open(CurrencyPickerMode mode, IReadOnlyCollection<CurrencyCode>? excluded)
    {
        Mode = mode;
        Message = null;
        Picker.ShowFavoriteAction = mode == CurrencyPickerMode.AddFavorite;
        Picker.ResetAndExclude(excluded);
        IsOpen = true;
    }

    private void OnCurrencyChosen(object? sender, CurrencyInfo currency)
    {
        if (_disposed || !IsOpen) return;

        if (Mode == CurrencyPickerMode.ChangeSource)
        {
            SourceChange.Apply(_board, currency.Code);
            Close();
            return;
        }

        if (_board.ShowTemporary(currency.Code) == ShowCurrencyResult.LimitReached)
        {
            ShowMessage(_texts.TemporaryLimitReached(TemporaryList.MaxTemporaries));
            return;
        }

        // Shown / AlreadyTemporary / AlreadyFavorite (sélectionnée) ; IsSource / InvalidCode (masqués en principe) : on ferme.
        Close();
    }

    private void OnFavoriteRequested(object? sender, CurrencyInfo currency)
    {
        if (_disposed || !IsOpen || !IsAddMode) return;

        if (_board.AddFavorite(currency.Code) == AddFavoriteResult.LimitReached)
        {
            ShowMessage(_texts.FavoritesLimitReached(AppPreferences.MaxFavorites));
            return;
        }

        // Added ; AlreadyPresent / IsSource / InvalidCode (masqués en principe) : rien à ajouter, on ferme.
        Close();
    }

    private void OnBoardStateChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(IsFavoritesLimitReached));
        OnPropertyChanged(nameof(IsAddLimitReached));
        if (IsOpen && IsAddMode) ApplyExclusionsIfChanged();
    }

    /// <summary>
    /// Suit la source, les favorites et les temporaires pendant l'ajout. Le tableau publie à chaque frappe : les résultats
    /// ne sont recréés (défilement et sélection perdus) que si l'ensemble des exclusions a changé.
    /// </summary>
    private void ApplyExclusionsIfChanged()
    {
        var excluded = CurrentExclusions();
        if (excluded.SetEquals(Picker.Excluded)) return;
        Picker.SetExcluded(excluded);
    }

    /// <summary>Source, favorites et temporaires présentes (masquées en mode ajout).</summary>
    private HashSet<CurrencyCode> CurrentExclusions()
    {
        var state = _board.State;
        var excluded = new HashSet<CurrencyCode>(state.Quotes.Count + 1) { state.Source };
        foreach (var quote in state.Quotes) excluded.Add(quote.Currency.Code);
        return excluded;
    }

    private void ShowMessage(string message)
    {
        Message = message;
        _announcer.Announce(message);
    }
}
