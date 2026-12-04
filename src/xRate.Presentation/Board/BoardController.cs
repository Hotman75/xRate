using xRate.Core.Board;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Core.History;
using xRate.Core.Parsing;
using xRate.Core.Rates.Adjustments;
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
/// <item>Écritures via <see cref="PreferencesUpdater"/> ; l'épingle n'est pas persistée (LastAmountText = texte source, sans clause de date).</item>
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
    // Phase 7b : date des taux demandée (mode de session, jamais persisté) ; null = taux courants.
    private DateOnly? _asOf;
    // Phase 7b : la date vient de la clause de la saisie (une saisie sans clause la retire) ; false = SetAsOf.
    private bool _asOfFromInput;
    // Phase 7b : taux de la date demandée (voir BoardController.Rates.cs).
    private readonly DatedRatesSession _dated;
    // Phase 7b : frais et taux personnalisés des préférences.
    private RateAdjustment _adjustment;
    // Phase 7b : requête multi-devises saisie (« 100 usd + 50 gbp ») ; son total est recalculé à chaque état.
    private ConversionQuery? _query;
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

    /// <summary>Contrôleur sans taux datés : en mode daté (<see cref="SetAsOf"/>), toute paire est introuvable.</summary>
    public BoardController(
        IRatesService rates,
        IPreferencesService preferences,
        PreferencesUpdater updater,
        IHistoryService history,
        ICurrencyCatalog catalog,
        IUiDispatcher dispatcher,
        BoardControllerOptions? options = null)
        : this(rates, preferences, updater, history, catalog, dispatcher, (IHistoricalRates?)null, options)
    {
    }

    /// <summary>Phase 7b : contrôleur avec les taux d'une date passée (<see cref="SetAsOf"/>, clause « … on 2024-03-01 »).</summary>
    /// <param name="historicalRates">Taux datés ; null = aucun (toute paire introuvable en mode daté).</param>
    public BoardController(
        IRatesService rates,
        IPreferencesService preferences,
        PreferencesUpdater updater,
        IHistoryService history,
        ICurrencyCatalog catalog,
        IUiDispatcher dispatcher,
        IHistoricalRates? historicalRates,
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
        _lastFavoriteSelected = _selected;
        _adjustment = RateAdjustmentFactory.FromPreferences(p);
        _dated = new DatedRatesSession(historicalRates, RunOnUi, OnDatedRateLoaded, _lifetime.Token);
        // Revue phase 7b : jamais de retour en mode daté au relancement (un ancien texte mémorisé perd sa clause).
        _sourceText = StripDateClause(p.LastAmountText ?? _options.DefaultAmountText);
        _persistedAmountText = _sourceText;
        var startInput = EvaluateBoard(_sourceText);
        ApplyBoardInput(startInput);
        SelectQueryTargetFavorite(startInput);
        InitializeTypedTarget(startInput.Target);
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
        var input = EvaluateBoard(text);

        // v1.1 : une devise tapée dans le texte (« 100 usd ») devient la source.
        // Phase 7b : pas pour une requête multi-devises (la source ne change pas, §2.7).
        bool sourceChanged = input.Query is null
            && input.Source.Currency is { } typed
            && FavoritesManager.NormalizeCode(typed) is { } code
            && !IsSame(code, _source)
            && ChangeSource(code);

        ApplyBoardInput(input);
        // Retours 2.0 §1.3: the typed target selects its row or shows a temporary currency; one publication.
        bool temporaryAdded = ApplyTypedTarget(input.Target, text);
        Publish();
        if (sourceChanged || temporaryAdded) StartSparklines();
    }

    public bool SetRowText(CurrencyCode row, string text)
    {
        if (_disposed || !IsRow(row)) return false;
        text ??= string.Empty;
        if (_pin is { } pin && pin.Code == row && string.Equals(pin.Text, text, StringComparison.Ordinal)) return true;

        if (AmountInputEvaluator.EvaluateRow(text, UserCulture.Current) is not { } amount) return false;
        if (BoardBuilder.ApplyRowEdit(_source, row, amount, Rows(), CreateRateLookup(), _sparklines, temporaryCount: _temporaries.Count) is null) return false;

        ConfirmProvisional(row);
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
        if (_disposed || !IsRow(code)) return;
        // Clicked by the user: a provisional temporary is adopted (D4), even when already selected.
        ConfirmProvisional(code);
        if (_selected == code) return;

        SelectRow(code);
        Publish();
    }

    /// <summary>
    /// Phase 7b : taux d'une date passée (aujourd'hui = taux courants). Les taux de la date sont chargés par
    /// <see cref="DatedRatesSession"/> ; tant qu'ils manquent, les lignes n'ont pas de montant (jamais le taux du jour).
    /// Une date future ou antérieure au 4 janvier 1999 est signalée dans <see cref="BoardRateContext.DatedError"/>.
    /// </summary>
    public void SetAsOf(DateOnly? date)
    {
        if (_disposed) return;

        // Revue phase 7b : une date venue de la saisie est désormais pilotée par la pastille ; sa clause quitte le
        // texte (le « × » retire la date ET la clause), puis le texte est republié.
        bool textChanged = _asOfFromInput && _pin is null && StripClauseFromSourceText();
        _asOfFromInput = false;
        if (SetAsOfCore(date) | textChanged) Publish();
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
        var market = CreateMarketLookup();
        var rateOf = Adjust(market);
        var rows = Rows();
        int temporaryCount = _temporaries.Count;
        if (_pin is { } pin)
        {
            var edit = BoardBuilder.ApplyRowEdit(_source, pin.Code, pin.Amount, rows, rateOf, _sparklines, market, temporaryCount);
            if (edit is not null)
            {
                _query = null;
                _sourceAmount = edit.SourceAmount;
                _sourceText = _formatAmount(edit.SourceAmount);
                // Revue phase 7b : la clause quitte le texte, la date reste mais n'est plus liée à la saisie
                // (comme après le « × » ou la pastille : seul SetAsOf la change désormais).
                _asOfFromInput = false;
                _error = null;
                _errorKind = BoardInputError.None;
                return new BoardState(_source, _sourceText, _sourceAmount, AmountDriver.Row(pin.Code, pin.Amount), edit.Quotes, _selected, null)
                {
                    Context = ComputeContext(),
                    TemporaryLimitReached = _temporaryLimitReached,
                };
            }

            // Taux devenu inconnu : la source reprend la main avec le dernier montant calculé.
            _pin = null;
        }

        BoardQuerySummary? summary = null;
        if (_query is not null) summary = ComputeQueryTotal(market);

        var quotes = BoardBuilder.Build(_source, _sourceAmount, rows, rateOf, _sparklines, market, temporaryCount);
        return new BoardState(_source, _sourceText, _sourceAmount, AmountDriver.Source, quotes, _selected, _error, _errorKind)
        {
            Context = ComputeContext(),
            Query = summary,
            TemporaryLimitReached = _temporaryLimitReached,
        };
    }

    // ---- Pilote et source ----

    private static SourceInput EvaluateSource(string text) => AmountInputEvaluator.EvaluateSource(text, UserCulture.Current);

    private BoardInput EvaluateBoard(string text) => AmountInputEvaluator.EvaluateBoard(text, UserCulture.Current, Today());

    private string StripDateClause(string text) => AmountInputEvaluator.StripDateClause(text, UserCulture.Current, Today());

    /// <summary>Retire la clause de date du texte source et relit la saisie (même montant) ; true si le texte a changé.</summary>
    private bool StripClauseFromSourceText()
    {
        string stripped = StripDateClause(_sourceText);
        if (string.Equals(stripped, _sourceText, StringComparison.Ordinal)) return false;
        _sourceText = stripped;
        var input = EvaluateBoard(stripped);
        ApplyInput(input.Source);
        _query = input.Query;
        return true;
    }

    private void ApplyInput(SourceInput input)
    {
        _sourceAmount = input.Amount;
        _errorKind = input.Error;
        _error = input.Error switch
        {
            BoardInputError.AmountTooHigh => _options.AmountTooHighText,
            BoardInputError.DivisionByZero => _options.DivisionByZeroText,
            BoardInputError.InvalidExpression => _options.InvalidExpressionText,
            BoardInputError.InvalidDate => _options.InvalidDateText,
            BoardInputError.DateInFuture => _options.DateInFutureText,
            BoardInputError.DateTooOld => _options.NoRatesBeforeText,
            _ => null,
        };
    }

    /// <summary>
    /// Phase 7b : lecture v1 (<see cref="ApplyInput"/>), requête multi-devises (total recalculé par <see cref="ComputeState"/>)
    /// et date de la clause finale (une saisie sans clause retire la date venue d'une saisie précédente, pas celle
    /// choisie par <see cref="SetAsOf"/>). The typed target (« … to jpy ») is handled by <see cref="ApplyTypedTarget"/>.
    /// </summary>
    private void ApplyBoardInput(BoardInput input)
    {
        ApplyInput(input.Source);
        _query = input.Query;

        if (input.AsOf is { } date)
        {
            _asOfFromInput = true;
            SetAsOfCore(date);
        }
        else if (_asOfFromInput && !IsDateError(input.Source.Error))
        {
            _asOfFromInput = false;
            SetAsOfCore(null);
        }
    }

    /// <summary>
    /// Startup only: « … to jpy » of the remembered multi-currency query selects JPY when it is a favorite (phase 7b
    /// behavior kept; never a temporary currency at startup, D3).
    /// </summary>
    private void SelectQueryTargetFavorite(BoardInput input)
    {
        if (input.Query?.Target is { } target && IndexOfFavorite(target) >= 0 && _selected != target) SelectRow(target);
    }

    private static bool IsDateError(BoardInputError error) =>
        error is BoardInputError.InvalidDate or BoardInputError.DateInFuture or BoardInputError.DateTooOld;

    /// <summary>La source redevient pilote ; son montant est relu depuis le texte affiché (sans changer de devise).</summary>
    private void DropPin()
    {
        if (_pin is null) return;
        _pin = null;
        var input = EvaluateBoard(_sourceText);
        ApplyInput(input.Source);
        _query = input.Query;
    }

    /// <summary>
    /// Change la source selon <see cref="FavoritesManager.SetSource"/> (une favorite devenue source est remplacée
    /// par l'ancienne source, la sélection suit) et persiste le changement.
    /// Retours 2.0 D9: a temporary currency that becomes the source leaves its place to the old source, which becomes
    /// temporary (the selection follows). A selected temporary currency stays selected.
    /// </summary>
    private bool ChangeSource(string code)
    {
        if (!CurrencyCode.TryParse(code, out var newSource)) return false;

        var oldSource = _source;
        var scratch = new AppPreferences
        {
            SourceCurrency = _source.Value,
            Favorites = _favorites.Select(f => f.Code.Value).ToList(),
            SelectedFavorite = SelectedFavorite()?.Value,
        };
        if (!new FavoritesManager(scratch).SetSource(code)) return false;

        bool selectedIsTemporary = _selected is { } current && _temporaries.Contains(current);
        int temporaryIndex = _temporaries.IndexOf(newSource);

        _source = newSource;
        _favorites = ResolveFavorites(scratch.Favorites);
        var favoriteSelection = ResolveSelected(scratch.SelectedFavorite);
        _lastFavoriteSelected = favoriteSelection;

        if (temporaryIndex >= 0)
        {
            _temporaries.ReplaceAt(temporaryIndex, InfoOf(oldSource));
            if (_provisional?.Code == newSource) _provisional = null;
            if (_selected == newSource) _selected = oldSource;
        }
        else if (!selectedIsTemporary)
        {
            _selected = favoriteSelection;
        }

        PruneTemporaries();
        if (_selected is not { } selected || !IsRow(selected)) _selected = FallbackSelection();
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

    /// <param name="promotions">
    /// Temporary currencies promoted by <see cref="AddFavorite"/> during the writes just ended: those the file did not keep
    /// return to the temporaries (<see cref="RestoreRefusedPromotions"/>).
    /// </param>
    private bool SyncFavoritesFromPreferences(IReadOnlyList<CurrencyCode>? promotions = null)
    {
        if (_disposed) return false;

        var p = _preferences.Current;
        var favorites = ResolveFavorites(p.Favorites);
        if (favorites.Select(f => f.Code).SequenceEqual(_favorites.Select(f => f.Code))) return false;

        _favorites = favorites;
        // Retours 2.0 §1.3: a temporary currency that became a favorite elsewhere leaves the temporaries (still shown).
        PruneTemporaries();
        if (promotions is { Count: > 0 }) RestoreRefusedPromotions(promotions);
        if (_pin is { } pin && !IsRow(pin.Code)) DropPin();
        if (_selected is not { } selected || !IsRow(selected))
        {
            _selected = ResolveSelected(p.SelectedFavorite) ?? FallbackSelection();
        }
        if (_selected is { } kept && IndexOfFavorite(kept) >= 0) _lastFavoriteSelected = kept;
        else if (_lastFavoriteSelected is { } last && IndexOfFavorite(last) < 0) _lastFavoriteSelected = ResolveSelected(p.SelectedFavorite);
        Publish();
        StartSparklines();
        return true;
    }

    // ---- Persistance ----

    /// <summary>Mémorise le texte source sans sa clause de date (revue phase 7b : jamais de mode daté au relancement).</summary>
    private void PersistAmountTextIfChanged()
    {
        string text = StripDateClause(_sourceText);
        if (string.Equals(text, _persistedAmountText, StringComparison.Ordinal)) return;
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
            // All the writes ended: a promoted temporary is now a favorite in the file, or was refused.
            var promotions = TakePendingPromotions();
            bool rejected = Interlocked.Exchange(ref _favoritesPersistRejected, 0) != 0;
            if (!_preferencesChangeDeferred && !rejected) return;
            _preferencesChangeDeferred = false;
            SyncFavoritesFromPreferences(promotions);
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
                ++_sparklineVersion, _source, Rows().Select(f => f.Code).ToArray())).ConfigureAwait(false);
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
        // Phase 7b : frais et taux personnalisés suivis tout de suite (le contrôleur ne les écrit jamais).
        bool adjusted = RefreshAdjustment();
        // Une de nos écritures est en attente ou en cours : le fichier peut être en retard sur l'affichage
        // (commande arrivée pendant l'écriture). Rattrapé par EndWrite à la fin de la dernière écriture.
        if (Volatile.Read(ref _writesInFlight) > 0)
        {
            _preferencesChangeDeferred = true;
            if (adjusted) Publish();
            return;
        }
        if (!SyncFavoritesFromPreferences() && adjusted) Publish();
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
