using xRate.Core.Board;
using xRate.Core.Currencies;
using xRate.Core.Settings;
using xRate.Presentation.Board;

namespace xRate.Presentation.Rating;

/// <summary>
/// Compte les conversions réussies pour la demande de note (<see cref="RatingPolicy.RecordConversion"/>) :
/// une conversion = un montant resté stable <see cref="StableDelay"/> (anti-rebond pendant la frappe),
/// non nul, sans erreur de saisie, avec au moins un montant converti affiché. La même conversion
/// (source, montant, ligne épinglée) n'est comptée qu'une fois, et le premier état comptable (montant mémorisé,
/// même complété par des taux arrivés après la construction) sert de référence sans être compté.
/// Rien en démo ni une fois la note demandée.
/// Écoute <see cref="IBoardController.StateChanged"/> (thread UI) ; la minuterie vient du <see cref="TimeProvider"/>.
/// </summary>
public sealed class ConversionTracker : IDisposable
{
    /// <summary>Durée pendant laquelle le montant doit rester inchangé pour compter une conversion.</summary>
    public static readonly TimeSpan StableDelay = TimeSpan.FromSeconds(2);

    private readonly IBoardController _board;
    private readonly IPreferencesService _preferences;
    private readonly Func<Action<AppPreferences>, Task> _updatePreferences;
    private readonly TimeProvider _time;
    private readonly bool _isDemo;
    private readonly object _gate = new();

    private ConversionKey? _lastCounted;
    // First countable state (stored amount once rates are there, even if they arrive after construction):
    // reference only, never counted.
    private bool _baselineTaken;
    private ConversionKey? _pending;
    private ITimer? _timer;
    private bool _disposed;

    /// <param name="board">Tableau observé.</param>
    /// <param name="preferences">Lecture de l'état de la note (déjà demandée ?).</param>
    /// <param name="updatePreferences">Seul point d'écriture des préférences (PreferencesUpdater.UpdateAsync côté app).</param>
    /// <param name="time">Horloge et minuterie (jour local de la conversion).</param>
    /// <param name="isDemo">Mode démo : rien n'est compté.</param>
    public ConversionTracker(
        IBoardController board,
        IPreferencesService preferences,
        Func<Action<AppPreferences>, Task> updatePreferences,
        TimeProvider time,
        bool isDemo)
    {
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(preferences);
        ArgumentNullException.ThrowIfNull(updatePreferences);
        ArgumentNullException.ThrowIfNull(time);
        _board = board;
        _preferences = preferences;
        _updatePreferences = updatePreferences;
        _time = time;
        _isDemo = isDemo;

        if (_isDemo) return;
        _lastCounted = KeyOf(board.State);
        _baselineTaken = _lastCounted is not null;
        _board.StateChanged += OnBoardStateChanged;
    }

    /// <summary>Tâche de la dernière écriture lancée (tests, attente avant fermeture).</summary>
    internal Task LastWrite { get; private set; } = Task.CompletedTask;

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _timer?.Dispose();
            _timer = null;
            _pending = null;
        }
        if (!_isDemo) _board.StateChanged -= OnBoardStateChanged;
    }

    private void OnBoardStateChanged(object? sender, EventArgs e)
    {
        var key = KeyOf(_board.State);
        lock (_gate)
        {
            if (_disposed) return;
            if (!_baselineTaken && key is not null)
            {
                // State present at launch, completed later (rates loaded): the reference, not a conversion.
                _baselineTaken = true;
                _lastCounted = key;
                CancelPending();
                return;
            }
            if (key is null || key == _lastCounted)
            {
                // Saisie invalide, vide, ou retour à la conversion déjà comptée : rien en attente.
                CancelPending();
                return;
            }
            if (key == _pending) return; // Simple rafraîchissement (taux, courbes) : l'attente continue.

            _pending = key;
            if (_timer is null) _timer = _time.CreateTimer(OnStable, null, StableDelay, Timeout.InfiniteTimeSpan);
            else _timer.Change(StableDelay, Timeout.InfiniteTimeSpan);
        }
    }

    private void OnStable(object? state)
    {
        lock (_gate)
        {
            if (_disposed || _pending is not { } pending) return;
            _pending = null;
            _lastCounted = pending;
        }

        if (_preferences.Current.Rating is { PromptedUtc: not null }) return;

        var today = DateOnly.FromDateTime(_time.GetLocalNow().DateTime);
        LastWrite = RecordAsync(today);
    }

    private async Task RecordAsync(DateOnly today)
    {
        try
        {
            await _updatePreferences(p =>
            {
                p.Rating ??= new RatingState();
                new RatingPolicy(p.Rating).RecordConversion(today);
            }).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ObjectDisposedException)
        {
            System.Diagnostics.Debug.WriteLine($"ConversionTracker: unable to record conversion: {ex.Message}");
        }
    }

    private void CancelPending()
    {
        _pending = null;
        _timer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Conversion représentée par <paramref name="state"/> ; null si elle ne compte pas.</summary>
    private static ConversionKey? KeyOf(BoardState state)
    {
        if (state.Error is not null || state.ErrorKind != BoardInputError.None) return null;
        if (state.Amount is not { } amount || amount == 0 || !double.IsFinite(amount)) return null;
        if (!HasConvertedAmount(state.Quotes)) return null;
        return new ConversionKey(state.Source, amount, state.Driver.PinnedRow, state.Driver.PinnedAmount);
    }

    private static bool HasConvertedAmount(IReadOnlyList<FavoriteQuote> quotes)
    {
        foreach (var quote in quotes)
        {
            if (quote.Amount is not null) return true;
        }
        return false;
    }

    private sealed record ConversionKey(CurrencyCode Source, double Amount, CurrencyCode? PinnedRow, double? PinnedAmount);
}
