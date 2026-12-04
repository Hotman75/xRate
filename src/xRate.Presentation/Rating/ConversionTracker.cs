using xRate.Core.Board;
using xRate.Core.Currencies;
using xRate.Core.Settings;
using xRate.Presentation.Board;

namespace xRate.Presentation.Rating;

/// <summary>
/// Counts successful conversions for the rating prompt (<see cref="RatingPolicy.RecordConversion"/>):
/// a conversion = an amount that stayed stable for <see cref="StableDelay"/> (debounce while typing),
/// non-zero, without an input error, with at least one converted amount displayed. The same conversion
/// (source, amount, pinned row) is counted only once, and the first countable state (remembered amount,
/// even completed by rates that arrived after construction) serves as a reference without being counted.
/// Nothing in demo nor once the rating has been requested.
/// Listens to <see cref="IBoardController.StateChanged"/> (UI thread); the timer comes from the <see cref="TimeProvider"/>.
/// </summary>
public sealed class ConversionTracker : IDisposable
{
    /// <summary>How long the amount must stay unchanged to count a conversion.</summary>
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

    /// <param name="board">Observed board.</param>
    /// <param name="preferences">Reads the rating state (already requested?).</param>
    /// <param name="updatePreferences">Only write point for the preferences (PreferencesUpdater.UpdateAsync on the app side).</param>
    /// <param name="time">Clock and timer (local day of the conversion).</param>
    /// <param name="isDemo">Demo mode: nothing is counted.</param>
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

    /// <summary>Task of the last write started (tests, wait before closing).</summary>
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
                // Invalid or empty input, or back to the conversion already counted: nothing pending.
                CancelPending();
                return;
            }
            if (key == _pending) return; // Simple refresh (rates, curves): the wait continues.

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

    /// <summary>Conversion represented by <paramref name="state"/>; null if it does not count.</summary>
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
