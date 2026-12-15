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
/// Controller of the conversion board.
/// <list type="bullet">
/// <item>A single driver: the source, or a pinned row (code + exact typed amount).</item>
/// <item>A single recalculation function: <see cref="BoardBuilder.ApplyRowEdit"/> when pinned, otherwise <see cref="BoardBuilder.Build"/>.</item>
/// <item>The pin is dropped by: typing in the source, changing the source, Swap, editing another row,
/// removing the favorite (or the rate becoming unknown). It survives a rate refresh.</item>
/// <item>At most one <see cref="StateChanged"/> per command, and only if the state changed.</item>
/// <item>Writes go through <see cref="PreferencesUpdater"/>; the pin is not persisted (LastAmountText = source text, without date clause).</item>
/// </list>
/// Commands are called on the UI thread; service events are brought back to it.
/// Of the external preference changes, those of the favorites are followed (those received during a controller write
/// are applied at the end of it: the file may lag behind the display), as well as fees, custom rates and the trend
/// period (BoardController.Trend.cs).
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
    // Requested rates date (session mode, never persisted); null = current rates.
    private DateOnly? _asOf;
    // The date comes from the input clause (an input without a clause removes it); false = SetAsOf.
    private bool _asOfFromInput;
    // Rates of the requested date (see BoardController.Rates.cs).
    private readonly DatedRatesSession _dated;
    // Fees and custom rates from the preferences.
    private RateAdjustment _adjustment;
    // Typed multi-currency query ("100 usd + 50 gbp"); its total is recomputed on every state.
    private ConversionQuery? _query;
    private IReadOnlyDictionary<string, RateSeries>? _sparklines;
    // Period of the loaded _sparklines (their change percentage follows it until the next load).
    private TrendPeriod _sparklinePeriod = TrendPeriod.Week;
    private int _sparklineVersion;
    private string _persistedAmountText;
    private BoardState _state;
    private EventHandler? _stateChanged;
    private bool _sparklinesActive;
    private bool _disposed;

    // Favorites writes started by the controller and not yet finished (incremented on the UI thread,
    // decremented when the write returns). While there are any, Changed events are deferred: the file may not
    // yet contain the latest commands. A deferred Changed is caught up at the end of the last write.
    private int _writesInFlight;
    private bool _preferencesChangeDeferred;

    // 1 when the file refused one of our favorites mutations (add, move): the write may then
    // raise no Changed, and the display would be out of step. Set by the mutation (updater thread),
    // consumed by EndWrite, which realigns the display with the file.
    private int _favoritesPersistRejected;

    // 1 during a RefreshAsync (RefreshIfStaleAsync does not start another).
    private int _refreshing;

    /// <summary>Controller without dated rates: in dated mode (<see cref="SetAsOf"/>), every pair is not found.</summary>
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

    /// <summary>Controller with the rates of a past date (<see cref="SetAsOf"/>, clause "... on 2024-03-01").</summary>
    /// <param name="historicalRates">Dated rates; null = none (every pair not found in dated mode).</param>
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
        _trendPeriod = p.TrendPeriod.OrDefault();
        _dated = new DatedRatesSession(historicalRates, RunOnUi, OnDatedRateLoaded, _lifetime.Token);
        // Never back in dated mode on relaunch (an old remembered text loses its clause).
        _sourceText = StripDateClause(p.LastAmountText ?? _options.DefaultAmountText);
        _persistedAmountText = _sourceText;
        var startInput = EvaluateBoard(_sourceText);
        ApplyBoardInput(startInput);
        SelectQueryTargetFavorite(startInput);
        InitializeTypedTarget(startInput.Target);
        _state = ComputeState();

        _rates.SyncStateChanged += OnSyncStateChanged;
        _preferences.Changed += OnPreferencesChanged;
        // 7-day curves loaded lazily (network + history/ cache): on the first StateChanged subscriber,
        // or on the first RefreshAsync command. A controller nobody displays loads nothing.
    }

    public BoardState State => _state;

    /// <summary>
    /// State change. The first subscription triggers the loading of the 7-day curves.
    /// Subscribe on the UI thread, like the commands.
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

        // v1.1: a currency typed in the text ("100 usd") becomes the source.
        // Not for a multi-currency query (the source does not change).
        bool sourceChanged = input.Query is null
            && input.Source.Currency is { } typed
            && FavoritesManager.NormalizeCode(typed) is { } code
            && !IsSame(code, _source)
            && ChangeSource(code);

        ApplyBoardInput(input);
        // The typed target selects its row or shows a temporary currency; one publication.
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
        // v1.1 (SwapButton_Click): the source and the target currency swap, the source text is kept
        // and drives again. Here the target currency is the selected favorite.
        if (_disposed) return;
        if (_selected is { } selected) SetSource(selected);
    }

    public void Select(CurrencyCode code)
    {
        if (_disposed || !IsRow(code)) return;
        // Clicked by the user: a provisional temporary is adopted, even when already selected.
        ConfirmProvisional(code);
        if (_selected == code) return;

        SelectRow(code);
        Publish();
    }

    /// <summary>
    /// Rates of a past date (today = current rates). The rates of the date are loaded by
    /// <see cref="DatedRatesSession"/>; while they are missing, rows have no amount (never today's rate).
    /// A future date or one before Jan 4, 1999 is reported in <see cref="BoardRateContext.DatedError"/>.
    /// </summary>
    public void SetAsOf(DateOnly? date)
    {
        if (_disposed) return;

        // A date coming from the input is now driven by the chip; its clause leaves the
        // text (the "x" removes the date AND the clause), then the text is republished.
        bool textChanged = _asOfFromInput && _pin is null && StripClauseFromSourceText();
        _asOfFromInput = false;
        if (SetAsOfCore(date) | textChanged) Publish();
    }

    public async Task RefreshAsync(CancellationToken ct)
    {
        if (_disposed) return;
        // Explicit command: the curves will now follow source / favorites changes.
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
            return; // UI queue shut down (app closing): nothing left to display.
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

    // ---- Computation and publication ----

    /// <summary>Recomputes the state; raises <see cref="StateChanged"/> if it changed. UI thread.</summary>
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
            var edit = BoardBuilder.ApplyRowEdit(_source, pin.Code, pin.Amount, rows, rateOf, _sparklines, market, temporaryCount, _sparklinePeriod);
            if (edit is not null)
            {
                _query = null;
                _sourceAmount = edit.SourceAmount;
                _sourceText = _formatAmount(edit.SourceAmount);
                // The clause leaves the text, the date stays but is no longer tied to the input
                // (as after the "x" or the chip: only SetAsOf changes it now).
                _asOfFromInput = false;
                _error = null;
                _errorKind = BoardInputError.None;
                return new BoardState(_source, _sourceText, _sourceAmount, AmountDriver.Row(pin.Code, pin.Amount), edit.Quotes, _selected, null)
                {
                    Context = ComputeContext(),
                    TemporaryLimitReached = _temporaryLimitReached,
                };
            }

            // Rate became unknown: the source takes over again with the last computed amount.
            _pin = null;
        }

        BoardQuerySummary? summary = null;
        if (_query is not null) summary = ComputeQueryTotal(market);

        var quotes = BoardBuilder.Build(_source, _sourceAmount, rows, rateOf, _sparklines, market, temporaryCount, _sparklinePeriod);
        return new BoardState(_source, _sourceText, _sourceAmount, AmountDriver.Source, quotes, _selected, _error, _errorKind)
        {
            Context = ComputeContext(),
            Query = summary,
            IsComputed = SourceComputation.IsComputed(_sourceText, _sourceAmount, UserCulture.Current, Today()),
            TemporaryLimitReached = _temporaryLimitReached,
        };
    }

    // ---- Driver and source ----

    private static SourceInput EvaluateSource(string text) => AmountInputEvaluator.EvaluateSource(text, UserCulture.Current);

    private BoardInput EvaluateBoard(string text) => AmountInputEvaluator.EvaluateBoard(text, UserCulture.Current, Today());

    private string StripDateClause(string text) => AmountInputEvaluator.StripDateClause(text, UserCulture.Current, Today());

    /// <summary>Removes the date clause from the source text and rereads the input (same amount); true if the text changed.</summary>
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
    /// V1 reading (<see cref="ApplyInput"/>), multi-currency query (total recomputed by <see cref="ComputeState"/>)
    /// and date of the final clause (an input without a clause removes the date coming from a previous input, not the one
    /// chosen by <see cref="SetAsOf"/>). The typed target ("... to jpy") is handled by <see cref="ApplyTypedTarget"/>.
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
    /// Startup only: "... to jpy" of the remembered multi-currency query selects JPY when it is a favorite (behavior
    /// kept; never a temporary currency at startup).
    /// </summary>
    private void SelectQueryTargetFavorite(BoardInput input)
    {
        if (input.Query?.Target is { } target && IndexOfFavorite(target) >= 0 && _selected != target) SelectRow(target);
    }

    private static bool IsDateError(BoardInputError error) =>
        error is BoardInputError.InvalidDate or BoardInputError.DateInFuture or BoardInputError.DateTooOld;

    /// <summary>The source drives again; its amount is reread from the displayed text (without changing currency).</summary>
    private void DropPin()
    {
        if (_pin is null) return;
        _pin = null;
        var input = EvaluateBoard(_sourceText);
        ApplyInput(input.Source);
        _query = input.Query;
    }

    /// <summary>
    /// Changes the source according to <see cref="FavoritesManager.SetSource"/> (a favorite that became the source is replaced
    /// by the old source, the selection follows) and persists the change.
    /// A temporary currency that becomes the source leaves its place to the old source, which becomes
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
        // Source first: the favorites are resolved against it (a favorite equal to the old source must not be dropped).
        bool sourceChanged = ApplyExternalSource(p.SourceCurrency);
        var favorites = ResolveFavorites(p.Favorites);
        if (!sourceChanged && favorites.Select(f => f.Code).SequenceEqual(_favorites.Select(f => f.Code))) return false;

        _favorites = favorites;
        // A temporary currency that became a favorite elsewhere leaves the temporaries (still shown).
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

    /// <summary>
    /// Source changed by another process (Command Palette extension, <c>SetDefaultPairAsync</c>): applied like
    /// <see cref="ChangeSource"/> on the session state (pin dropped, a temporary that became the source leaves its place
    /// to the old source, the selection follows), but never written back: the file already holds it. False when the
    /// source is unchanged or unreadable. The caller then resolves the favorites and the selection.
    /// </summary>
    private bool ApplyExternalSource(string? raw)
    {
        if (!CurrencyCode.TryParse(raw, out var newSource) || newSource == _source) return false;

        DropPin();
        var oldSource = _source;
        int temporaryIndex = _temporaries.IndexOf(newSource);
        if (temporaryIndex >= 0)
        {
            _temporaries.ReplaceAt(temporaryIndex, InfoOf(oldSource));
            if (_provisional?.Code == newSource) _provisional = null;
        }
        if (_selected == newSource) _selected = temporaryIndex >= 0 ? oldSource : null;
        if (_lastFavoriteSelected == newSource) _lastFavoriteSelected = null;

        _source = newSource;
        return true;
    }

    // ---- Persistance ----

    /// <summary>Remembers the source text without its date clause (never dated mode on relaunch).</summary>
    private void PersistAmountTextIfChanged()
    {
        string text = StripDateClause(_sourceText);
        if (string.Equals(text, _persistedAmountText, StringComparison.Ordinal)) return;
        _persistedAmountText = text;
        Persist(p => p.LastAmountText = text);
    }

    /// <summary>Write with no effect on the favorites list (typed text, selection).</summary>
    private void Persist(Action<AppPreferences> mutate) => Persist(mutate, changesFavorites: false);

    /// <summary>Write that modifies the favorites list (add, remove, move, source change).</summary>
    private void PersistFavorites(Action<AppPreferences> mutate) => Persist(mutate, changesFavorites: true);

    /// <param name="changesFavorites">
    /// True: until the write is finished, Changed events are deferred (see <see cref="_writesInFlight"/>).
    /// Other writes do not hinder <see cref="SyncFavoritesFromPreferences"/>, which only reads the favorites:
    /// an external change is then applied immediately, even while typing.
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
            // Updater closed (app ending): nothing will be written.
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
                    // Favorites not written (file locked, access denied...): the display is realigned with the file.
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
    /// End of a controller write. On the last one, a preferences change ignored in the meantime is
    /// caught up: the file then contains our commands, and any external modification made in the meantime
    /// (the updater rereads the preferences before applying our mutations).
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
    /// Favorites mutation refused by the file (modified in the meantime): the end of the write will realign
    /// the display with the preferences, even if no Changed is raised. Called from the mutation.
    /// </summary>
    private void MarkFavoritesPersistRejected() => Volatile.Write(ref _favoritesPersistRejected, 1);

    // ---- Courbes 7 jours ----

    /// <summary>First subscriber: loads the curves once, then follows them (source, favorites).</summary>
    private void ActivateSparklines()
    {
        if (_sparklinesActive || _disposed) return;
        _sparklinesActive = true;
        StartSparklines();
    }

    /// <summary>Reloads the curves, only once enabled (see <see cref="StateChanged"/>).</summary>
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
                ++_sparklineVersion, _source, Rows().Select(f => f.Code).ToArray(), _trendPeriod)).ConfigureAwait(false);
            if (_disposed || request.Quotes.Length == 0) return;

            var result = await _history.GetSparklinesAsync(request.Source, request.Quotes, request.Period, ct).ConfigureAwait(false);
            await InvokeOnUiAsync(() =>
            {
                if (_disposed || request.Version != _sparklineVersion) return false;
                _sparklines = result;
                _sparklinePeriod = request.Period;
                return Publish();
            }).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Controller closed or refresh cancelled.
        }
        catch (Exception ex)
        {
            // The curves are secondary: the board stays usable without them.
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
        // Trend period followed immediately (never written by the controller): the curves reload for it.
        if (RefreshTrendPeriod()) StartSparklines();
        // Fees and custom rates followed immediately (the controller never writes them).
        bool adjusted = RefreshAdjustment();
        // One of our writes is pending or running: the file may lag behind the display
        // (command arrived during the write). Caught up by EndWrite at the end of the last write.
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
        // UI queue shut down (app closing): the action will never run, so we do not wait indefinitely.
        if (!queued) tcs.TrySetCanceled();
        return tcs.Task;
    }

    private static bool IsSame(string a, CurrencyCode b) => string.Equals(a, b.Value, StringComparison.OrdinalIgnoreCase);

    /// <summary>Pinned row: code, exact amount and text typed.</summary>
    private sealed record PinnedRow(CurrencyCode Code, double Amount, string Text);

    private sealed record SparklineRequest(int Version, CurrencyCode Source, CurrencyCode[] Quotes, TrendPeriod Period);
}
