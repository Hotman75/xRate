using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Currencies;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Paire par défaut v1 (settings.json), menu « … » de la carte source. Même sémantique que la v1.1
/// (MainWindow : SetDefaultButton / ResetDefaultButton / CheckDefaultStatus) :
/// <list type="bullet">
/// <item>Set : écrit la paire courante (source → favorite sélectionnée, sinon la 1re) comme paire par défaut ;</item>
/// <item>Reset : revient à la paire par défaut enregistrée (source, puis sélection) sans écrire settings.json.
/// Le changement de source peut échanger l'ancienne source avec une favorite (comme Swap) ; une devise par défaut
/// absente des favorites y est ajoutée si la limite le permet, sinon un message l'explique ;
/// la source redevient pilote du montant ;</item>
/// <item>les deux commandes ne sont actives que si la paire courante n'est pas déjà la paire par défaut.</item>
/// </list>
/// La paire enregistrée est relue à chaque activation (<see cref="Reload"/>) : l'extension v1 peut l'avoir changée.
/// </summary>
public sealed partial class DefaultPairViewModel : ObservableObject, IDisposable
{
    private readonly IBoardController _board;
    private readonly IDefaultPairStore _store;
    private readonly IAnnouncer _announcer;
    private readonly IAppTexts _texts;
    private bool _disposed;

    /// <param name="board">Tableau : paire courante, changement de source et sélection.</param>
    /// <param name="store">Lecture / écriture de la paire par défaut (settings.json v1).</param>
    /// <param name="announcer">Annonces de confirmation au lecteur d'écran.</param>
    /// <param name="texts">Textes localisés des confirmations.</param>
    public DefaultPairViewModel(IBoardController board, IDefaultPairStore store, IAnnouncer announcer, IAppTexts texts)
    {
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(texts);
        _board = board;
        _store = store;
        _announcer = announcer;
        _texts = texts;

        Default = _store.Load();
        UpdateStatus();
        _board.StateChanged += OnBoardStateChanged;
    }

    /// <summary>Paire par défaut enregistrée (dernière lecture ou dernier Set réussi).</summary>
    [ObservableProperty]
    public partial DefaultPair Default { get; private set; }

    /// <summary>Paire affichée : source → favorite sélectionnée (sinon la 1re) ; null sans favorite.</summary>
    [ObservableProperty]
    public partial DefaultPair? CurrentPair { get; private set; }

    /// <summary>La paire affichée est la paire par défaut (Set et Reset sont alors inactifs, comme en v1.1).</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SetDefaultCommand), nameof(ResetDefaultCommand))]
    public partial bool IsCurrentPairDefault { get; private set; }

    /// <summary>Relit la paire par défaut sur le disque (activation de la fenêtre).</summary>
    public void Reload()
    {
        if (_disposed) return;
        Default = _store.Load();
        UpdateStatus();
    }

    /// <summary>« Set as default pair » : enregistre la paire affichée, puis l'annonce.</summary>
    [RelayCommand(CanExecute = nameof(CanSetDefault))]
    private async Task SetDefaultAsync()
    {
        if (CurrentPair is not { } pair) return;
        try
        {
            await _store.SaveAsync(pair);
        }
        catch (Exception ex)
        {
            // Non enregistrée (quelle qu'en soit la cause : commande asynchrone, rien ne doit remonter) :
            // on garde ce qui est réellement sur le disque, sans annonce trompeuse.
            System.Diagnostics.Debug.WriteLine($"DefaultPairViewModel: default pair not saved: {ex.Message}");
            Reload();
            return;
        }

        if (_disposed) return;
        Default = pair;
        UpdateStatus();
        _announcer.Announce(_texts.DefaultPairSaved(pair.From.Value, pair.To.Value));
    }

    private bool CanSetDefault() => !IsCurrentPairDefault && CurrentPair is not null;

    /// <summary>
    /// « Reset to default pair » : remet la source par défaut (settings.json n'est pas écrit ; comme Swap,
    /// <see cref="IBoardController.SetSource"/> peut échanger l'ancienne source avec une favorite), puis sélectionne
    /// la devise par défaut. Absente des favorites, elle y est ajoutée (<see cref="IBoardController.AddFavorite"/>)
    /// si la limite le permet ; sinon <see cref="IAppTexts.DefaultPairFavoritesFull"/> est annoncé.
    /// Rend enfin la main à la source (v1.1 : <c>_isFromActive = true</c>).
    /// Annonce le retour seulement si la paire affichée est bien la paire par défaut.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanResetDefault))]
    private void ResetDefault()
    {
        var target = Default;

        if (_board.State.Source != target.From) _board.SetSource(target.From);

        bool favoritesFull = false;
        if (!ContainsFavorite(_board.State, target.To) && target.To != _board.State.Source)
        {
            favoritesFull = _board.AddFavorite(target.To) == AddFavoriteResult.LimitReached;
        }
        if (ContainsFavorite(_board.State, target.To)) _board.Select(target.To);

        // Source inchangée mais une ligne épinglée pilotait : la source redevient pilote.
        if (_board.State.Driver.PinnedRow is not null) _board.SetSourceText(_board.State.SourceText);

        UpdateStatus();
        if (IsCurrentPairDefault)
            _announcer.Announce(_texts.DefaultPairRestored(target.From.Value, target.To.Value));
        else if (favoritesFull)
            _announcer.Announce(_texts.DefaultPairFavoritesFull);
    }

    private bool CanResetDefault() => !IsCurrentPairDefault;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _board.StateChanged -= OnBoardStateChanged;
    }

    private void OnBoardStateChanged(object? sender, EventArgs e) => UpdateStatus();

    private void UpdateStatus()
    {
        CurrentPair = PairOf(_board.State);
        IsCurrentPairDefault = CurrentPair == Default;
        SetDefaultCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Même règle que le graphe : favorite sélectionnée, sinon la 1re ; null sans favorite.</summary>
    internal static DefaultPair? PairOf(BoardState state)
    {
        CurrencyCode? quote = state.Selected ?? (state.Quotes.Count > 0 ? state.Quotes[0].Currency.Code : null);
        return quote is { } q && q != state.Source ? new DefaultPair(state.Source, q) : null;
    }

    private static bool ContainsFavorite(BoardState state, CurrencyCode code)
    {
        foreach (var quote in state.Quotes)
        {
            if (quote.Currency.Code == code) return true;
        }
        return false;
    }
}
