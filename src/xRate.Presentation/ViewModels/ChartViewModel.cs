using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Charting;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Core.History;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;
using xRate.Presentation.Formatting;
using xRate.Presentation.Text;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Carte du graphe d'historique : une seule paire, source → favorite sélectionnée (par défaut la 1re),
/// plage 1S / 1M / 1A / 5A, géométrie calculée par Core Charting, lecture au survol ou au clavier.
/// Masquage : <see cref="AppPreferences.ShowHistoryChart"/> (carte absente) et
/// <see cref="AppPreferences.IsChartExpanded"/> (carte repliée) ; plage mémorisée dans <see cref="AppPreferences.ChartRange"/>.
/// La série n'est demandée que lorsque la carte est affichée et dépliée.
/// </summary>
public sealed partial class ChartViewModel : ObservableObject, IDisposable
{
    private readonly IBoardController _board;
    private readonly IHistoryService _history;
    private readonly IPreferencesService _preferences;
    private readonly Func<Action<AppPreferences>, Task> _updatePreferences;
    private readonly IUiDispatcher _dispatcher;
    private readonly ChartPadding _padding;
    private readonly IAppTexts _texts;

    private CancellationTokenSource? _loadCts;
    private int _loadVersion;
    private ChartLoadKey? _loadedKey;
    private readonly ChartSeriesCache _cache = new();
    private DelayedLoadingIndicator? _loadingIndicator;
    private double _width;
    private double _height;
    private bool _disposed;

    // Plage de la série affichée (et de sa géométrie) : les textes la suivent, pas Range, qui peut la devancer
    // pendant un chargement. Mise à jour avec Series.
    private HistoryRange _seriesRange;

    /// <param name="board">Tableau : fournit la source et la favorite sélectionnée.</param>
    /// <param name="history">Séries d'historique (cache local).</param>
    /// <param name="preferences">Lecture des préférences et notification des changements.</param>
    /// <param name="updatePreferences">Seul point d'écriture des préférences (PreferencesUpdater.UpdateAsync côté app).</param>
    /// <param name="dispatcher">Thread UI (les changements de préférences peuvent arriver d'ailleurs).</param>
    /// <param name="padding">Marges de la zone de tracé ; par défaut celles du prototype validé.</param>
    /// <param name="texts">Textes localisés (nom accessible, résumé) ; par défaut l'anglais de référence.</param>
    /// <param name="comparison">Choix Compare partagés avec la liste des favorites ; null : session propre à la carte.</param>
    public ChartViewModel(
        IBoardController board,
        IHistoryService history,
        IPreferencesService preferences,
        Func<Action<AppPreferences>, Task> updatePreferences,
        IUiDispatcher dispatcher,
        ChartPadding? padding = null,
        IAppTexts? texts = null,
        ComparisonSession? comparison = null)
        : this(board, history, preferences, updatePreferences, dispatcher, null, null, null, false, padding, texts, null, comparison)
    {
    }

    /// <summary>
    /// Phase 7b §2.6 : même carte, avec plage libre (« Custom », From / To / Apply), statistiques Low / High / Avg
    /// sur la série complète et export CSV (masqué en démo). Phase 11 : zoom (annoncé au Narrateur) et mode Compare.
    /// </summary>
    /// <param name="board">Tableau : fournit la source et la favorite sélectionnée.</param>
    /// <param name="history">Séries d'historique des plages prédéfinies (cache local).</param>
    /// <param name="preferences">Lecture des préférences et notification des changements.</param>
    /// <param name="updatePreferences">Seul point d'écriture des préférences.</param>
    /// <param name="dispatcher">Thread UI.</param>
    /// <param name="rangeService">Séries d'une plage libre et séries complètes (statistiques, CSV).</param>
    /// <param name="fileDialogs">Enregistrement du CSV.</param>
    /// <param name="isDemo">Mode démo : export CSV indisponible.</param>
    /// <param name="time">Aujourd'hui (validation de la plage libre) et minuterie de « Saved ».</param>
    /// <param name="padding">Marges de la zone de tracé.</param>
    /// <param name="texts">Textes localisés.</param>
    /// <param name="announcer">Phase 11 : annonces Narrateur du zoom (« Showing … to … ») ; null : aucune annonce.</param>
    /// <param name="comparison">Phase 11 : choix du mode Compare partagés avec la liste des favorites ; null : session propre.</param>
    public ChartViewModel(
        IBoardController board,
        IHistoryService history,
        IPreferencesService preferences,
        Func<Action<AppPreferences>, Task> updatePreferences,
        IUiDispatcher dispatcher,
        IHistoryRangeService rangeService,
        IFileDialogs fileDialogs,
        bool isDemo,
        TimeProvider time,
        ChartPadding? padding = null,
        IAppTexts? texts = null,
        IAnnouncer? announcer = null,
        ComparisonSession? comparison = null)
        : this(
            board, history, preferences, updatePreferences, dispatcher,
            time ?? throw new ArgumentNullException(nameof(time)),
            rangeService ?? throw new ArgumentNullException(nameof(rangeService)),
            fileDialogs ?? throw new ArgumentNullException(nameof(fileDialogs)),
            isDemo,
            padding, texts, announcer, comparison)
    {
        InitCustomRangeDates();
    }

    // Constructeur commun : tous les services sont posés avant le premier état (paire, cache, Compare).
    private ChartViewModel(
        IBoardController board,
        IHistoryService history,
        IPreferencesService preferences,
        Func<Action<AppPreferences>, Task> updatePreferences,
        IUiDispatcher dispatcher,
        TimeProvider? time,
        IHistoryRangeService? rangeService,
        IFileDialogs? fileDialogs,
        bool isDemo,
        ChartPadding? padding,
        IAppTexts? texts,
        IAnnouncer? announcer,
        ComparisonSession? comparison)
    {
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(preferences);
        ArgumentNullException.ThrowIfNull(updatePreferences);
        ArgumentNullException.ThrowIfNull(dispatcher);
        _board = board;
        _history = history;
        _preferences = preferences;
        _updatePreferences = updatePreferences;
        _dispatcher = dispatcher;
        _padding = padding ?? ChartPadding.HistoryChart;
        _texts = texts ?? EnglishAppTexts.Instance;
        _rangeService = rangeService;
        _fileDialogs = fileDialogs;
        _isDemo = isDemo;
        if (time is not null) _time = time;
        _announcer = announcer;
        _comparison = comparison ?? new ComparisonSession(preferences, updatePreferences, dispatcher);
        Comparison = new ComparisonViewModel(
            history, rangeService, _cache, dispatcher, () => _time, _padding, _texts, ToggleComparedAsync);

        PairText = string.Empty;
        RateText = AmountFormatter.Unknown;
        TrendText = string.Empty;
        AxisLabels = [];
        HoverText = string.Empty;
        AccessibleName = string.Empty;
        AccessibleSummary = string.Empty;

        Layout = ChartLayout.Empty(0, 0);
        ApplyPreferences(_preferences.Current);
        _seriesRange = Range;
        ApplyPair(_board.State);
        RefreshCompare();
        RefreshTexts();

        _board.StateChanged += OnBoardStateChanged;
        _preferences.Changed += OnPreferencesChanged;
        _comparison.Changed += OnComparisonChanged;
    }

    /// <summary>Plages proposées, dans l'ordre d'affichage (phase 11 : 1W, 1M, 3M, 1Y, 5Y, Max).</summary>
    public static IReadOnlyList<HistoryRange> Ranges => HistoryRangeLadder.Steps;

    /// <summary>Plage affichée (mémorisée dans les préférences).</summary>
    [ObservableProperty]
    public partial HistoryRange Range { get; private set; }

    /// <summary>Réglage « Show history chart ».</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsVisible), nameof(IsContentVisible))]
    public partial bool IsChartEnabled { get; private set; }

    /// <summary>Carte dépliée (true) ou repliée.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsContentVisible))]
    public partial bool IsExpanded { get; private set; }

    /// <summary>Devise de base de la paire (source du tableau).</summary>
    [ObservableProperty]
    public partial CurrencyCode Base { get; private set; }

    /// <summary>Devise cotée (favorite sélectionnée, sinon la 1re) ; null sans favorite.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsVisible), nameof(IsContentVisible))]
    public partial CurrencyCode? Quote { get; private set; }

    /// <summary>Série affichée ; null tant qu'aucune donnée n'est disponible.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStale))]
    public partial RateSeries? Series { get; private set; }

    /// <summary>Géométrie de la courbe à la taille courante (vide sans données ou sans taille).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasData))]
    public partial ChartLayout Layout { get; private set; }

    /// <summary>Variation sur la plage (pastille ▲▼) ; null avec moins de 2 points.</summary>
    [ObservableProperty]
    public partial Trend? Trend { get; private set; }

    /// <summary>Point lu au survol ou au clavier ; null hors lecture.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHover))]
    public partial ChartHit? Hover { get; private set; }

    /// <summary>Chargement de la série en cours.</summary>
    [ObservableProperty]
    public partial bool IsLoading { get; private set; }

    /// <summary>
    /// Phase 11 T22 : anneau de chargement, affiché seulement quand <see cref="IsLoading"/> dure plus de 150 ms
    /// (une série servie par le cache ne le fait jamais clignoter).
    /// </summary>
    [ObservableProperty]
    public partial bool IsLoadingIndicatorVisible { get; private set; }

    // Textes (taux, axe, bulle, accessibilité) : ChartViewModel.Texts.cs.

    /// <summary>Carte présente dans la mise en page : réglage activé et au moins une favorite.</summary>
    public bool IsVisible => IsChartEnabled && Quote is not null;

    /// <summary>Courbe affichée : carte présente et dépliée.</summary>
    public bool IsContentVisible => IsVisible && IsExpanded;

    /// <summary>Il y a une courbe à dessiner.</summary>
    public bool HasData => !Layout.IsEmpty;

    /// <summary>Série servie depuis un cache périmé (rafraîchissement échoué).</summary>
    public bool IsStale => Series?.IsStale ?? false;

    /// <summary>Une lecture (survol / clavier) est en cours.</summary>
    public bool HasHover => Hover is not null;

    /// <summary>Charge la série si la carte est affichée et que la paire ou la plage a changé.</summary>
    public Task LoadAsync() => EnsureLoadedAsync();

    /// <summary>Recharge la série même si elle est déjà chargée (après un rafraîchissement des taux, par exemple).</summary>
    public Task ReloadAsync()
    {
        _cache.Clear();
        _loadedKey = null;
        Comparison.Invalidate();
        return EnsureLoadedAsync();
    }

    /// <summary>
    /// Phase 11 T22 : oublie les séries gardées en mémoire (taux rafraîchis) ; la courbe affichée reste jusqu'au
    /// prochain changement de paire ou de plage, qui redemande la série.
    /// </summary>
    public void InvalidateSeriesCache()
    {
        _cache.Clear();
        Comparison.Invalidate();
    }

    /// <summary>Nouvelle taille de la surface de dessin (graphe simple et graphe Compare) : recalcule la géométrie, la lecture garde son index.</summary>
    public void Resize(double width, double height)
    {
        // Phase 11 : le graphe Compare occupe la même surface.
        Comparison.Resize(width, height);
        if (width == _width && height == _height) return;
        _width = width;
        _height = height;
        RebuildLayout(keepHoverIndex: true);
    }

    /// <summary>Survol au pointeur : point le plus proche de <paramref name="x"/>.</summary>
    public void HoverAt(double x) => SetUserHover(ChartHitTester.Nearest(Layout, x));

    /// <summary>Lecture du point d'index <paramref name="index"/> (borné à la série).</summary>
    public void HoverIndex(int index) => SetUserHover(ChartHitTester.At(Layout, index));

    /// <summary>
    /// Flèches gauche/droite : déplace la lecture de <paramref name="delta"/> points.
    /// Sans lecture en cours, commence au dernier point.
    /// </summary>
    public void MoveHover(int delta) =>
        SetUserHover(Hover is { } hit
            ? ChartHitTester.At(Layout, hit.Index + delta)
            : ChartHitTester.At(Layout, Layout.Samples.Count - 1));

    /// <summary>Fin de la lecture (pointeur sorti, perte de focus, Échap).</summary>
    public void ClearHover() => SetUserHover(null);

    /// <summary>Change la plage, la mémorise et recharge la série.</summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task SelectRangeAsync(HistoryRange range)
    {
        // Phase 7b : choisir une plage prédéfinie quitte la plage libre (même si c'est la plage mémorisée).
        if (range == Range && !IsCustomRange) return;
        ClearZoom(); // Phase 11 : un segment efface l'état zoomé.
        IsCustomRange = false;
        Range = range;
        var load = EnsureLoadedAsync();
        await WritePreferencesAsync(p => p.ChartRange = range);
        await load;
    }

    /// <summary>Replie / déplie la carte et mémorise l'état.</summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task ToggleExpandedAsync()
    {
        bool expanded = !IsExpanded;
        IsExpanded = expanded;
        var load = EnsureLoadedAsync();
        await WritePreferencesAsync(p => p.IsChartExpanded = expanded);
        await load;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _board.StateChanged -= OnBoardStateChanged;
        _preferences.Changed -= OnPreferencesChanged;
        _comparison.Changed -= OnComparisonChanged;
        _loadCts?.Cancel();
        _loadCts?.Dispose();
        _loadCts = null;
        _loadingIndicator?.Dispose();
        Comparison.Dispose();
        DisposeStatistics();
    }

    private Task EnsureLoadedAsync()
    {
        if (_disposed || !IsContentVisible || Quote is not { } quote) return Task.CompletedTask;
        Task single = EnsureSeriesLoadedAsync(quote);
        // Mode Compare : la série seule reste chargée (en-tête, retour au graphe simple), les séries comparées en plus.
        return IsCompare ? Task.WhenAll(single, LoadComparisonAsync()) : single;
    }

    private async Task EnsureSeriesLoadedAsync(CurrencyCode quote)
    {
        ChartLoadKey key = CurrentKey(quote);
        if (_loadedKey == key)
        {
            // Retour à la série affichée (plage A → B → A) pendant le chargement de B : B est abandonné,
            // sinon sa série s'afficherait sous la plage A.
            if (IsLoading)
            {
                _loadCts?.Cancel();
                _loadVersion++;
                IsLoading = false;
            }
            return;
        }

        // Phase 11 T22 : paire ou plage déjà vue pendant la session, courbe affichée tout de suite.
        if (_cache.TryGet(key, out RateSeries? cached))
        {
            ShowCachedSeries(key, cached);
            return;
        }

        _loadCts?.Cancel();
        _loadCts?.Dispose();
        var cts = new CancellationTokenSource();
        _loadCts = cts;
        int version = ++_loadVersion;
        IsLoading = true;

        try
        {
            RateSeries? series;
            bool cacheKey = true;
            try
            {
                series = await FetchChartSeriesAsync(key, cts.Token);
            }
            catch (OperationCanceledException) when (cts.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException or OperationCanceledException)
            {
                // Le service d'historique sert déjà le cache en cas de panne : ici, simplement aucune donnée.
                series = null;
            }
            catch (Exception ex)
            {
                // Erreur imprévue (appel « fire-and-forget ») : aucune donnée, et la paire sera redemandée.
                System.Diagnostics.Debug.WriteLine($"ChartViewModel: history unavailable: {ex.Message}");
                series = null;
                cacheKey = false;
            }

            if (_disposed || version != _loadVersion) return;
            if (cacheKey) _loadedKey = key;
            if (series is not null) _cache.Set(key, series);
            IsLoading = false;
            _seriesRange = key.Range;
            Series = series;
            RebuildLayout(keepHoverIndex: false);
            ShowStatistics(key, series, version);
        }
        finally
        {
            // Seule la dernière requête pilote l'indicateur (une plus récente l'a remis à true).
            if (version == _loadVersion && IsLoading) IsLoading = false;
        }
    }

    /// <summary>Affiche une série du cache : toute requête en cours est abandonnée (jamais la courbe d'une autre clé).</summary>
    private void ShowCachedSeries(ChartLoadKey key, RateSeries series)
    {
        _loadCts?.Cancel();
        _loadCts?.Dispose();
        _loadCts = null;
        int version = ++_loadVersion;
        IsLoading = false;
        _loadedKey = key;
        _seriesRange = key.Range;
        Series = series;
        RebuildLayout(keepHoverIndex: false);
        ShowStatistics(key, series, version);
    }

    // Statistiques masquées en Compare : rien n'est demandé (elles reviennent en quittant le mode).
    private void ShowStatistics(ChartLoadKey key, RateSeries? series, int version)
    {
        if (IsCompare) ClearStatistics();
        else StartStatistics(key, series, version);
    }

    partial void OnIsLoadingChanged(bool value)
    {
        // _dispatcher est null pendant l'initialisation des propriétés générées.
        if (_dispatcher is null) return;
        _loadingIndicator ??= new DelayedLoadingIndicator(() => _time, _dispatcher, visible => IsLoadingIndicatorVisible = visible);
        if (value) _loadingIndicator.Start();
        else _loadingIndicator.Stop();
    }

    private void RebuildLayout(bool keepHoverIndex)
    {
        var series = Series;
        Layout = series is null
            ? ChartLayout.Empty(_width, _height)
            : ChartGeometry.Build(series.Points, _width, _height, _padding);
        Trend = series is null ? null : TrendCalculator.Compute(series.Points);
        Hover = keepHoverIndex && Hover is { } hit ? ChartHitTester.At(Layout, hit.Index) : null;
        RefreshTexts();
    }

    private void OnBoardStateChanged(object? sender, EventArgs e)
    {
        bool pairChanged = ApplyPair(_board.State);
        // Phase 11 : favorites ajoutées, retirées ou réordonnées, sélection : séries comparées à revoir.
        bool compareChanged = RefreshCompare();
        if (pairChanged || compareChanged) _ = EnsureLoadedAsync();
        if (!pairChanged) RefreshRateTexts(); // Même paire (frappe, nouveaux taux) : seul le taux courant a pu changer.
    }

    private void OnPreferencesChanged(object? sender, EventArgs e)
    {
        if (_dispatcher.HasThreadAccess) ApplyPreferencesAndLoad();
        else _dispatcher.Post(ApplyPreferencesAndLoad);
    }

    private void ApplyPreferencesAndLoad()
    {
        if (_disposed) return;
        ApplyPreferences(_preferences.Current);
        RefreshCompare();
        _ = EnsureLoadedAsync();
    }

    private void ApplyPreferences(AppPreferences p)
    {
        IsChartEnabled = p.ShowHistoryChart;
        IsExpanded = p.IsChartExpanded;
        Range = Enum.IsDefined(p.ChartRange) ? p.ChartRange : HistoryRange.Month;
    }

    /// <summary>Met à jour la paire depuis le tableau ; true si elle a changé (l'ancienne courbe est alors effacée).</summary>
    private bool ApplyPair(BoardState state)
    {
        CurrencyCode? quote = BoardTarget.CodeOf(state);
        if (state.Source == Base && quote == Quote) return false;

        Base = state.Source;
        Quote = quote;

        // Phase 11 T22 : paire déjà vue, sa courbe s'affiche aussitôt (sans passer par l'état vide).
        if (quote is { } q && IsContentVisible && _cache.TryGet(CurrentKey(q), out RateSeries? cached))
        {
            ShowCachedSeries(CurrentKey(q), cached);
            return true;
        }

        // Une courbe d'une autre paire serait trompeuse : on l'efface jusqu'au prochain chargement.
        _loadCts?.Cancel();
        _loadVersion++;
        _loadedKey = null;
        IsLoading = false;
        _seriesRange = Range;
        Series = null;
        RebuildLayout(keepHoverIndex: false);
        ClearStatistics();
        return true;
    }

    private async Task WritePreferencesAsync(Action<AppPreferences> mutate)
    {
        try
        {
            await _updatePreferences(mutate);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Préférence non mémorisée : l'affichage courant reste valable pour la session.
        }
    }
}
