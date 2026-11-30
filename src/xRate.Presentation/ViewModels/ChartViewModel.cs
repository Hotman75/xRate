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
    private (CurrencyCode Base, CurrencyCode Quote, HistoryRange Range)? _loadedKey;
    private double _width;
    private double _height;
    private bool _disposed;

    /// <param name="board">Tableau : fournit la source et la favorite sélectionnée.</param>
    /// <param name="history">Séries d'historique (cache local).</param>
    /// <param name="preferences">Lecture des préférences et notification des changements.</param>
    /// <param name="updatePreferences">Seul point d'écriture des préférences (PreferencesUpdater.UpdateAsync côté app).</param>
    /// <param name="dispatcher">Thread UI (les changements de préférences peuvent arriver d'ailleurs).</param>
    /// <param name="padding">Marges de la zone de tracé ; par défaut celles du prototype validé.</param>
    /// <param name="texts">Textes localisés (nom accessible, résumé) ; par défaut l'anglais de référence.</param>
    public ChartViewModel(
        IBoardController board,
        IHistoryService history,
        IPreferencesService preferences,
        Func<Action<AppPreferences>, Task> updatePreferences,
        IUiDispatcher dispatcher,
        ChartPadding? padding = null,
        IAppTexts? texts = null)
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

        PairText = string.Empty;
        RateText = AmountFormatter.Unknown;
        TrendText = string.Empty;
        AxisLabels = [];
        HoverText = string.Empty;
        AccessibleName = string.Empty;
        AccessibleSummary = string.Empty;

        Layout = ChartLayout.Empty(0, 0);
        ApplyPreferences(_preferences.Current);
        ApplyPair(_board.State);
        RefreshTexts();

        _board.StateChanged += OnBoardStateChanged;
        _preferences.Changed += OnPreferencesChanged;
    }

    /// <summary>Plages proposées, dans l'ordre d'affichage (1W, 1M, 1Y, 5Y).</summary>
    public static IReadOnlyList<HistoryRange> Ranges { get; } =
        [HistoryRange.Week, HistoryRange.Month, HistoryRange.Year, HistoryRange.FiveYears];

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

    // ---------- Textes (ChartTextFormatter, culture de l'utilisateur) ----------

    /// <summary>Taux courant de la paire : celui du tableau, sinon le dernier point de la série ; null si inconnu.</summary>
    [ObservableProperty]
    public partial double? CurrentRate { get; private set; }

    /// <summary>"EUR → USD" ; vide sans favorite.</summary>
    [ObservableProperty]
    public partial string PairText { get; private set; }

    /// <summary>Taux courant ("1,0969") ; "—" si inconnu.</summary>
    [ObservableProperty]
    public partial string RateText { get; private set; }

    /// <summary>Pastille de variation sur la plage ("+0,40 %") ; vide sans tendance.</summary>
    [ObservableProperty]
    public partial string TrendText { get; private set; }

    /// <summary>Libellés de l'axe des dates selon la plage, avec leur position.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<ChartAxisLabel> AxisLabels { get; private set; }

    /// <summary>Bulle de lecture ("12 nov. · 1,0942") ; vide hors lecture.</summary>
    [ObservableProperty]
    public partial string HoverText { get; private set; }

    /// <summary>Nom accessible du graphe ("EUR to USD history chart") ; vide sans favorite.</summary>
    [ObservableProperty]
    public partial string AccessibleName { get; private set; }

    /// <summary>Résumé accessible (nom, plage, taux, variation) ; vide sans favorite.</summary>
    [ObservableProperty]
    public partial string AccessibleSummary { get; private set; }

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
        _loadedKey = null;
        return EnsureLoadedAsync();
    }

    /// <summary>Nouvelle taille de la surface de dessin : recalcule la géométrie, la lecture garde son index.</summary>
    public void Resize(double width, double height)
    {
        if (width == _width && height == _height) return;
        _width = width;
        _height = height;
        RebuildLayout(keepHoverIndex: true);
    }

    /// <summary>Survol au pointeur : point le plus proche de <paramref name="x"/>.</summary>
    public void HoverAt(double x) => Hover = ChartHitTester.Nearest(Layout, x);

    /// <summary>Lecture du point d'index <paramref name="index"/> (borné à la série).</summary>
    public void HoverIndex(int index) => Hover = ChartHitTester.At(Layout, index);

    /// <summary>
    /// Flèches gauche/droite : déplace la lecture de <paramref name="delta"/> points.
    /// Sans lecture en cours, commence au dernier point.
    /// </summary>
    public void MoveHover(int delta) =>
        Hover = Hover is { } hit
            ? ChartHitTester.At(Layout, hit.Index + delta)
            : ChartHitTester.At(Layout, Layout.Samples.Count - 1);

    /// <summary>Fin de la lecture (pointeur sorti, perte de focus, Échap).</summary>
    public void ClearHover() => Hover = null;

    /// <summary>Change la plage, la mémorise et recharge la série.</summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task SelectRangeAsync(HistoryRange range)
    {
        if (range == Range) return;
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
        _loadCts?.Cancel();
        _loadCts?.Dispose();
        _loadCts = null;
    }

    private async Task EnsureLoadedAsync()
    {
        if (_disposed || !IsContentVisible || Quote is not { } quote) return;

        (CurrencyCode Base, CurrencyCode Quote, HistoryRange Range) key = (Base, quote, Range);
        if (_loadedKey == key) return;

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
                series = await _history.GetSeriesAsync(key.Base, key.Quote, key.Range, cts.Token);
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
            IsLoading = false;
            Series = series;
            RebuildLayout(keepHoverIndex: false);
        }
        finally
        {
            // Seule la dernière requête pilote l'indicateur (une plus récente l'a remis à true).
            if (version == _loadVersion && IsLoading) IsLoading = false;
        }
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

    /// <summary>Recalcule les textes affichés (paire, taux, pastille, axe, bulle, accessibilité).</summary>
    private void RefreshTexts()
    {
        var culture = UserCulture.Current;
        CurrentRate = ResolveCurrentRate();

        if (Quote is { } quote)
        {
            PairText = ChartTextFormatter.Pair(Base, quote);
            AccessibleName = _texts.HistoryChartName(Base.Value, quote.Value);
            AccessibleSummary = ChartTextFormatter.AccessibleSummary(_texts, Base, quote, Range, CurrentRate, Trend, culture);
        }
        else
        {
            PairText = string.Empty;
            AccessibleName = string.Empty;
            AccessibleSummary = string.Empty;
        }

        RateText = ChartTextFormatter.Rate(CurrentRate, culture);
        TrendText = ChartTextFormatter.TrendPill(Trend, culture);
        AxisLabels = ChartTextFormatter.AxisLabels(Layout.DateTicks, Range, culture);
        HoverText = ChartTextFormatter.Hover(Hover, Range, culture);
    }

    /// <summary>Taux du tableau pour la favorite affichée, sinon dernier point de la série de la paire.</summary>
    private double? ResolveCurrentRate()
    {
        if (Quote is not { } quote) return null;
        foreach (var q in _board.State.Quotes)
        {
            if (q.Currency.Code == quote && q.Rate is { } rate && double.IsFinite(rate)) return rate;
        }
        return Series is { Points.Count: > 0 } series && series.Base == Base && series.Quote == quote
            ? series.Points[^1].Rate
            : null;
    }

    partial void OnHoverChanged(ChartHit? value)
    {
        // Pendant la construction, _texts n'est pas encore affecté (Layout initial).
        if (_texts is not null) HoverText = ChartTextFormatter.Hover(value, Range, UserCulture.Current);
    }

    partial void OnRangeChanged(HistoryRange value)
    {
        if (_texts is not null) RefreshTexts();
    }

    private void OnBoardStateChanged(object? sender, EventArgs e)
    {
        if (ApplyPair(_board.State)) _ = EnsureLoadedAsync();
        else RefreshTexts(); // Même paire : le taux courant a pu changer.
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
        CurrencyCode? quote = state.Selected ?? (state.Quotes.Count > 0 ? state.Quotes[0].Currency.Code : null);
        if (quote == state.Source) quote = null;
        if (state.Source == Base && quote == Quote) return false;

        Base = state.Source;
        Quote = quote;

        // Une courbe d'une autre paire serait trompeuse : on l'efface jusqu'au prochain chargement.
        _loadCts?.Cancel();
        _loadVersion++;
        _loadedKey = null;
        IsLoading = false;
        Series = null;
        RebuildLayout(keepHoverIndex: false);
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
