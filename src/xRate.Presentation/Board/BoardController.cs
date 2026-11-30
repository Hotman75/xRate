using xRate.Core.Board;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Core.History;
using xRate.Core.Services;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Preferences;

namespace xRate.Presentation.Board;

/// <summary>
/// Contrôleur du tableau de conversion (docs/v2/PHASE2.md, section A).
/// <list type="bullet">
/// <item>Un seul pilote : la source, ou une ligne épinglée (code + montant exact saisi).</item>
/// <item>Une seule fonction de recalcul : <see cref="BoardBuilder.ApplyRowEdit"/> si épingle, sinon <see cref="BoardBuilder.Build"/>.</item>
/// <item>L'épingle tombe : saisie dans la source, changement de source, Intervertir, édition d'une autre ligne,
/// retrait de la favorite (ou taux devenu inconnu). Elle survit au rafraîchissement des taux.</item>
/// <item>Au plus un <see cref="StateChanged"/> par commande, et seulement si l'état a changé.</item>
/// <item>Écritures via <see cref="PreferencesUpdater"/> ; l'épingle n'est pas persistée (LastAmountText = texte source).</item>
/// </list>
/// Les commandes s'appellent sur le thread UI ; les événements des services y sont ramenés.
/// Parmi les changements externes de préférences, seuls ceux des favorites sont suivis ; ceux reçus pendant
/// une écriture du contrôleur sont appliqués à la fin de celle-ci (le fichier peut être en retard sur l'affichage).
/// </summary>
public sealed partial class BoardController : IBoardController, IDisposable
{
    private readonly IRatesService _rates;
    private readonly IPreferencesService _preferences;
    private readonly PreferencesUpdater _updater;
    private readonly IHistoryService _history;
    private readonly ICurrencyCatalog _catalog;
    private readonly IUiDispatcher _dispatcher;
    private readonly BoardControllerOptions _options;
    private readonly Func<double, string> _formatAmount;
    private readonly CancellationTokenSource _lifetime = new();

    private CurrencyCode _source;
    private string _sourceText;
    private double? _sourceAmount;
    private string? _error;
    private BoardInputError _errorKind;
    private PinnedRow? _pin;
    private List<CurrencyInfo> _favorites;
    private CurrencyCode? _selected;
    private IReadOnlyDictionary<string, RateSeries>? _sparklines;
    private int _sparklineVersion;
    private string _persistedAmountText;
    private BoardState _state;
    private EventHandler? _stateChanged;
    private bool _sparklinesActive;
    private bool _disposed;

    // Écritures des favorites lancées par le contrôleur et pas encore terminées (incrément sur le thread UI,
    // décrément au retour de l'écriture). Tant qu'il y en a, les Changed sont différés : le fichier peut ne pas
    // encore contenir les dernières commandes. Un Changed différé est rattrapé à la fin de la dernière écriture.
    private int _writesInFlight;
    private bool _preferencesChangeDeferred;

    // 1 quand le fichier a refusé une de nos mutations de favorites (ajout, déplacement) : l'écriture peut alors
    // ne lever aucun Changed, et l'affichage serait décalé. Positionné par la mutation (thread de l'updater),
    // consommé par EndWrite qui recale l'affichage sur le fichier.
    private int _favoritesPersistRejected;

    // 1 pendant un RefreshAsync (RefreshIfStaleAsync ne relance pas).
    private int _refreshing;

    public BoardController(
        IRatesService rates,
        IPreferencesService preferences,
        PreferencesUpdater updater,
        IHistoryService history,
        ICurrencyCatalog catalog,
        IUiDispatcher dispatcher,
        BoardControllerOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(rates);
        ArgumentNullException.ThrowIfNull(preferences);
        ArgumentNullException.ThrowIfNull(updater);
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(dispatcher);

        _rates = rates;
        _preferences = preferences;
        _updater = updater;
        _history = history;
        _catalog = catalog;
        _dispatcher = dispatcher;
        _options = options ?? new BoardControllerOptions();
        _formatAmount = _options.FormatAmount ?? BoardControllerOptions.DefaultFormatAmount;

        var p = preferences.Current;
        _source = CurrencyCode.TryParse(p.SourceCurrency, out var source)
            ? source
            : CurrencyCode.Parse(new AppPreferences().SourceCurrency);
        _favorites = ResolveFavorites(p.Favorites);
        _selected = ResolveSelected(p.SelectedFavorite);
        _sourceText = p.LastAmountText ?? _options.DefaultAmountText;
        _persistedAmountText = _sourceText;
        ApplyInput(EvaluateSource(_sourceText));
        _state = ComputeState();

        _rates.SyncStateChanged += OnSyncStateChanged;
        _preferences.Changed += OnPreferencesChanged;
        // Courbes 7 j chargées paresseusement (réseau + cache history/) : au premier abonné à StateChanged,
        // ou à la première commande RefreshAsync. Un contrôleur que personne n'affiche ne charge rien.
    }

    public BoardState State => _state;

    /// <summary>
    /// Changement d'état. Le premier abonnement déclenche le chargement des courbes 7 jours.
    /// Abonnement sur le thread UI, comme les commandes.
    /// </summary>
    public event EventHandler? StateChanged
    {
        add
        {
            _stateChanged += value;
            if (value is not null) ActivateSparklines();
        }
        remove => _stateChanged -= value;
    }

    public void SetSourceText(string text)
    {
        if (_disposed) return;
        text ??= string.Empty;
        if (_pin is null && string.Equals(text, _sourceText, StringComparison.Ordinal)) return;

        _pin = null;
        _sourceText = text;
        var input = EvaluateSource(text);

        // v1.1 : une devise tapée dans le texte (« 100 usd ») devient la source.
        bool sourceChanged = input.Currency is { } typed
            && FavoritesManager.NormalizeCode(typed) is { } code
            && !IsSame(code, _source)
            && ChangeSource(code);

        ApplyInput(input);
        Publish();
        if (sourceChanged) StartSparklines();
    }

    public bool SetRowText(CurrencyCode row, string text)
    {
        if (_disposed || IndexOfFavorite(row) < 0) return false;
        text ??= string.Empty;
        if (_pin is { } pin && pin.Code == row && string.Equals(pin.Text, text, StringComparison.Ordinal)) return true;

        if (AmountInputEvaluator.EvaluateRow(text, UserCulture.Current) is not { } amount) return false;
        if (BoardBuilder.ApplyRowEdit(_source, row, amount, _favorites, CreateRateLookup(), _sparklines) is null) return false;

        _pin = new PinnedRow(row, amount, text);
        _error = null;
        _errorKind = BoardInputError.None;
        Publish();
        return true;
    }

    public void SetSource(CurrencyCode code)
    {
        if (_disposed) return;
        if (FavoritesManager.NormalizeCode(code.Value) is not { } normalized || IsSame(normalized, _source)) return;

        DropPin();
        if (!ChangeSource(normalized)) return;
        Publish();
        StartSparklines();
    }

    public void Swap()
    {
        // v1.1 (SwapButton_Click) : la source et la devise d'arrivée s'échangent, le texte source est conservé
        // et redevient pilote. Ici la devise d'arrivée est la favorite sélectionnée.
        if (_disposed) return;
        if (_selected is { } selected) SetSource(selected);
    }

    public void Select(CurrencyCode code)
    {
        if (_disposed || IndexOfFavorite(code) < 0 || _selected == code) return;

        _selected = code;
        string value = code.Value;
        Persist(p => new FavoritesManager(p).Select(value));
        Publish();
    }

    public async Task RefreshAsync(CancellationToken ct)
    {
        if (_disposed) return;
        // Commande explicite : les courbes suivront désormais les changements de source / favorites.
        _sparklinesActive = true;
        Interlocked.Increment(ref _refreshing);
        try
        {
            await _rates.ForceRefreshAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            Interlocked.Decrement(ref _refreshing);
        }
        try
        {
            await InvokeOnUiAsync(() => !_disposed && Publish()).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return; // File UI arrêtée (fermeture de l'app) : plus rien à afficher.
        }
        await LoadSparklinesAsync(ct).ConfigureAwait(false);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _rates.SyncStateChanged -= OnSyncStateChanged;
        _preferences.Changed -= OnPreferencesChanged;
        _lifetime.Cancel();
        _lifetime.Dispose();
    }

    // ---- Calcul et publication ----

    /// <summary>Recalcule l'état ; lève <see cref="StateChanged"/> s'il a changé. Thread UI.</summary>
    private bool Publish()
    {
        var next = ComputeState();
        PersistAmountTextIfChanged();
        if (BoardStateEquality.AreEqual(_state, next)) return false;

        _state = next;
        _stateChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private BoardState ComputeState()
    {
        var rateOf = CreateRateLookup();
        if (_pin is { } pin)
        {
            var edit = BoardBuilder.ApplyRowEdit(_source, pin.Code, pin.Amount, _favorites, rateOf, _sparklines);
            if (edit is not null)
            {
                _sourceAmount = edit.SourceAmount;
                _sourceText = _formatAmount(edit.SourceAmount);
                _error = null;
                _errorKind = BoardInputError.None;
                return new BoardState(_source, _sourceText, _sourceAmount, AmountDriver.Row(pin.Code, pin.Amount), edit.Quotes, _selected, null);
            }

            // Taux devenu inconnu : la source reprend la main avec le dernier montant calculé.
            _pin = null;
        }

        var quotes = BoardBuilder.Build(_source, _sourceAmount, _favorites, rateOf, _sparklines);
        return new BoardState(_source, _sourceText, _sourceAmount, AmountDriver.Source, quotes, _selected, _error, _errorKind);
    }

    private Func<string, string, double?> CreateRateLookup()
    {
        string source = _source.Value;
        var codes = new string[_favorites.Count];
        for (int i = 0; i < codes.Length; i++) codes[i] = _favorites[i].Code.Value;
        var rates = _rates.GetCachedRates(source, codes);

        return (from, to) =>
            string.Equals(from, source, StringComparison.OrdinalIgnoreCase) && rates.TryGetValue(to, out double rate) ? rate : null;
    }

    // ---- Pilote et source ----

    private static SourceInput EvaluateSource(string text) => AmountInputEvaluator.EvaluateSource(text, UserCulture.Current);

    private void ApplyInput(SourceInput input)
    {
        _sourceAmount = input.Amount;
        _errorKind = input.Error;
        _error = input.Error switch
        {
            BoardInputError.AmountTooHigh => _options.AmountTooHighText,
            BoardInputError.DivisionByZero => _options.DivisionByZeroText,
            BoardInputError.InvalidExpression => _options.InvalidExpressionText,
            _ => null,
        };
    }

    /// <summary>La source redevient pilote ; son montant est relu depuis le texte affiché (sans changer de devise).</summary>
    private void DropPin()
    {
        if (_pin is null) return;
        _pin = null;
        ApplyInput(EvaluateSource(_sourceText));
    }

    /// <summary>
    /// Change la source selon <see cref="FavoritesManager.SetSource"/> (une favorite devenue source est remplacée
    /// par l'ancienne source, la sélection suit) et persiste le changement.
    /// </summary>
    private bool ChangeSource(string code)
    {
        if (!CurrencyCode.TryParse(code, out var newSource)) return false;

        var scratch = new AppPreferences
        {
            SourceCurrency = _source.Value,
            Favorites = _favorites.Select(f => f.Code.Value).ToList(),
            SelectedFavorite = _selected?.Value,
        };
        if (!new FavoritesManager(scratch).SetSource(code)) return false;

        _source = newSource;
        _favorites = ResolveFavorites(scratch.Favorites);
        _selected = ResolveSelected(scratch.SelectedFavorite);
        PersistFavorites(p => new FavoritesManager(p).SetSource(code));
        return true;
    }

    // ---- Favorites ----

    private List<CurrencyInfo> ResolveFavorites(IEnumerable<string>? codes)
    {
        var result = new List<CurrencyInfo>();
        if (codes is null) return result;

        foreach (var raw in codes)
        {
            if (!CurrencyCode.TryParse(raw, out var code) || code == _source) continue;
            if (result.Exists(f => f.Code == code)) continue;
            result.Add(_catalog.TryGet(code.Value, out var info) ? info : new CurrencyInfo(code, code.Value, CurrencyKind.Fiat, null));
            if (result.Count == AppPreferences.MaxFavorites) break;
        }
        return result;
    }

    private CurrencyCode? ResolveSelected(string? selected)
    {
        if (CurrencyCode.TryParse(selected, out var code) && IndexOfFavorite(code) >= 0) return code;
        return _favorites.Count > 0 ? _favorites[0].Code : null;
    }

    private int IndexOfFavorite(CurrencyCode code)
    {
        for (int i = 0; i < _favorites.Count; i++)
        {
            if (_favorites[i].Code == code) return i;
        }
        return -1;
    }

    private void SyncFavoritesFromPreferences()
    {
        if (_disposed) return;

        var p = _preferences.Current;
        var favorites = ResolveFavorites(p.Favorites);
        if (favorites.Select(f => f.Code).SequenceEqual(_favorites.Select(f => f.Code))) return;

        _favorites = favorites;
        if (_pin is { } pin && IndexOfFavorite(pin.Code) < 0) DropPin();
        if (_selected is not { } selected || IndexOfFavorite(selected) < 0) _selected = ResolveSelected(p.SelectedFavorite);
        Publish();
        StartSparklines();
    }

    // ---- Persistance ----

    private void PersistAmountTextIfChanged()
    {
        if (string.Equals(_sourceText, _persistedAmountText, StringComparison.Ordinal)) return;
        string text = _sourceText;
        _persistedAmountText = text;
        Persist(p => p.LastAmountText = text);
    }

    /// <summary>Écriture sans effet sur la liste des favorites (texte saisi, sélection).</summary>
    private void Persist(Action<AppPreferences> mutate) => Persist(mutate, changesFavorites: false);

    /// <summary>Écriture qui modifie la liste des favorites (ajout, retrait, déplacement, changement de source).</summary>
    private void PersistFavorites(Action<AppPreferences> mutate) => Persist(mutate, changesFavorites: true);

    /// <param name="changesFavorites">
    /// True : tant que l'écriture n'est pas terminée, les Changed sont différés (voir <see cref="_writesInFlight"/>).
    /// Les autres écritures ne gênent pas <see cref="SyncFavoritesFromPreferences"/>, qui ne lit que les favorites :
    /// un changement externe reste alors appliqué tout de suite, même pendant la frappe.
    /// </param>
    private void Persist(Action<AppPreferences> mutate, bool changesFavorites)
    {
        Task write;
        if (changesFavorites) Interlocked.Increment(ref _writesInFlight);
        try
        {
            write = _updater.UpdateAsync(mutate);
        }
        catch (Exception ex)
        {
            // Updater fermé (fin de l'app) : rien ne sera écrit.
            System.Diagnostics.Debug.WriteLine($"BoardController: preferences update refused: {ex.Message}");
            if (changesFavorites) EndWrite();
            return;
        }

        write.ContinueWith(
            static (t, state) =>
            {
                if (t.IsFaulted)
                {
                    System.Diagnostics.Debug.WriteLine($"BoardController: preferences update failed: {t.Exception?.GetBaseException().Message}");
                }
                if (state is BoardController controller)
                {
                    // Favorites non écrites (fichier verrouillé, accès refusé…) : l'affichage est recalé sur le fichier.
                    if (t.IsFaulted) controller.MarkFavoritesPersistRejected();
                    controller.EndWrite();
                }
            },
            changesFavorites ? this : null,
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    /// <summary>
    /// Fin d'une écriture du contrôleur. À la dernière, un changement de préférences ignoré entre-temps est
    /// rattrapé : le fichier contient alors nos commandes, et toute modification externe intervenue entre-temps
    /// (l'updater relit les préférences avant d'appliquer nos mutations).
    /// </summary>
    private void EndWrite()
    {
        if (Interlocked.Decrement(ref _writesInFlight) > 0) return;
        RunOnUi(() =>
        {
            if (_disposed || Volatile.Read(ref _writesInFlight) > 0) return;
            bool rejected = Interlocked.Exchange(ref _favoritesPersistRejected, 0) != 0;
            if (!_preferencesChangeDeferred && !rejected) return;
            _preferencesChangeDeferred = false;
            SyncFavoritesFromPreferences();
        });
    }

    /// <summary>
    /// Mutation de favorites refusée par le fichier (modifié entre-temps) : la fin de l'écriture recalera
    /// l'affichage sur les préférences, même si aucun Changed n'est levé. Appelé depuis la mutation.
    /// </summary>
    private void MarkFavoritesPersistRejected() => Volatile.Write(ref _favoritesPersistRejected, 1);

    // ---- Courbes 7 jours ----

    /// <summary>Premier abonné : charge les courbes une fois, puis les suit (source, favorites).</summary>
    private void ActivateSparklines()
    {
        if (_sparklinesActive || _disposed) return;
        _sparklinesActive = true;
        StartSparklines();
    }

    /// <summary>Recharge les courbes, seulement une fois activées (voir <see cref="StateChanged"/>).</summary>
    private void StartSparklines()
    {
        if (!_sparklinesActive || _disposed) return;
        _ = LoadSparklinesAsync(_lifetime.Token);
    }

    private async Task LoadSparklinesAsync(CancellationToken ct)
    {
        try
        {
            var request = await InvokeOnUiAsync(() => new SparklineRequest(
                ++_sparklineVersion, _source, _favorites.Select(f => f.Code).ToArray())).ConfigureAwait(false);
            if (_disposed || request.Quotes.Length == 0) return;

            var result = await _history.GetSparklinesAsync(request.Source, request.Quotes, ct).ConfigureAwait(false);
            await InvokeOnUiAsync(() =>
            {
                if (_disposed || request.Version != _sparklineVersion) return false;
                _sparklines = result;
                return Publish();
            }).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Contrôleur fermé ou rafraîchissement annulé.
        }
        catch (Exception ex)
        {
            // Les courbes sont accessoires : le tableau reste utilisable sans elles.
            System.Diagnostics.Debug.WriteLine($"BoardController: sparklines unavailable: {ex.Message}");
        }
    }

    // ---- Thread UI ----

    private void OnSyncStateChanged(object? sender, EventArgs e) => RunOnUi(() =>
    {
        if (!_disposed) Publish();
    });

    private void OnPreferencesChanged(object? sender, EventArgs e) => RunOnUi(() =>
    {
        if (_disposed) return;
        // Une de nos écritures est en attente ou en cours : le fichier peut être en retard sur l'affichage
        // (commande arrivée pendant l'écriture). Rattrapé par EndWrite à la fin de la dernière écriture.
        if (Volatile.Read(ref _writesInFlight) > 0)
        {
            _preferencesChangeDeferred = true;
            return;
        }
        SyncFavoritesFromPreferences();
    });

    private void RunOnUi(Action action)
    {
        if (_dispatcher.HasThreadAccess) action();
        else if (!_dispatcher.Post(action))
        {
            System.Diagnostics.Debug.WriteLine("BoardController: UI queue unavailable, event dropped.");
        }
    }

    private Task<T> InvokeOnUiAsync<T>(Func<T> func)
    {
        if (_dispatcher.HasThreadAccess)
        {
            try
            {
                return Task.FromResult(func());
            }
            catch (Exception ex)
            {
                return Task.FromException<T>(ex);
            }
        }

        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        bool queued = _dispatcher.Post(() =>
        {
            try
            {
                tcs.SetResult(func());
            }
            catch (Exception ex)
            {
                tcs.SetException(ex);
            }
        });
        // File UI arrêtée (fermeture de l'app) : l'action ne s'exécutera jamais, on n'attend pas indéfiniment.
        if (!queued) tcs.TrySetCanceled();
        return tcs.Task;
    }

    private static bool IsSame(string a, CurrencyCode b) => string.Equals(a, b.Value, StringComparison.OrdinalIgnoreCase);

    /// <summary>Ligne épinglée : code, montant exact et texte saisis.</summary>
    private sealed record PinnedRow(CurrencyCode Code, double Amount, string Text);

    private sealed record SparklineRequest(int Version, CurrencyCode Source, CurrencyCode[] Quotes);
}
