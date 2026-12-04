using System.Globalization;
using xRate.Core.Conversions;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;
using xRate.Presentation.Rating;

namespace xRate.Presentation.Conversions;

/// <summary>
/// Fills the conversion history (phase 7b §2.5).
/// <list type="bullet">
/// <item>Board: a conversion is recorded once its amount stayed unchanged <see cref="ConversionTracker.StableDelay"/>
/// (same rule as the rating tracker: non-zero amount, no error, a converted row; the state restored at launch is the
/// reference, never recorded). A rates refresh alone does not record again.</item>
/// <item>Clipboard shortcut and quick convert: <see cref="RecordAsync"/>.</item>
/// <item>Nothing when "Keep conversion history" is off (<see cref="AppPreferences.KeepConversionHistory"/>).
/// The history itself ignores a consecutive duplicate and keeps 200 entries.</item>
/// </list>
/// Listens to <see cref="IBoardController.StateChanged"/> (UI thread); the timer comes from the <see cref="TimeProvider"/>.
/// </summary>
public sealed class ConversionHistoryRecorder : IDisposable
{
    private readonly IBoardController _board;
    private readonly IConversionHistory _history;
    private readonly IPreferencesService _preferences;
    private readonly TimeProvider _time;
    private readonly Func<CultureInfo> _culture;
    private readonly IUiDispatcher? _dispatcher;
    private readonly object _gate = new();

    private BoardKey? _lastRecorded;
    private bool _baselineTaken;
    private BoardKey? _pending;
    private ITimer? _timer;
    private bool _disposed;

    /// <param name="board">Board observed.</param>
    /// <param name="history">Conversion history (conversions.json; in memory in demo mode).</param>
    /// <param name="preferences">"Keep conversion history" (read at each record).</param>
    /// <param name="time">Clock and timer.</param>
    /// <param name="culture">Culture of the expression of a pinned row; null = <see cref="UserCulture.Current"/>.</param>
    /// <param name="dispatcher">
    /// UI thread: the timer fires on the thread pool, the board state is read back on the UI thread. Null = read where
    /// the timer fires (tests with a manual clock).
    /// </param>
    public ConversionHistoryRecorder(
        IBoardController board,
        IConversionHistory history,
        IPreferencesService preferences,
        TimeProvider time,
        Func<CultureInfo>? culture = null,
        IUiDispatcher? dispatcher = null)
    {
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(preferences);
        ArgumentNullException.ThrowIfNull(time);
        _board = board;
        _history = history;
        _preferences = preferences;
        _time = time;
        _culture = culture ?? (() => UserCulture.Current);
        _dispatcher = dispatcher;

        _lastRecorded = KeyOf(board.State);
        _baselineTaken = _lastRecorded is not null;
        _board.StateChanged += OnBoardStateChanged;
    }

    /// <summary>True when "Keep conversion history" is on.</summary>
    public bool IsEnabled => _preferences.Current?.KeepConversionHistory ?? true;

    /// <summary>Task of the last write started (tests, wait before closing).</summary>
    internal Task LastWrite { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Records a free-text conversion (clipboard shortcut, quick convert); false when the history is off, the outcome
    /// failed or the history ignored it (same conversion as the newest entry). Never throws for an I/O failure.
    /// </summary>
    public Task<bool> RecordAsync(ConversionOutcome outcome, ConversionOrigin origin)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        if (_disposed || !IsEnabled) return Task.FromResult(false);
        if (ConversionRecords.FromOutcome(outcome, origin, _time.GetUtcNow()) is not { } record) return Task.FromResult(false);
        var write = AddAsync(record);
        LastWrite = write;
        return write;
    }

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
        _board.StateChanged -= OnBoardStateChanged;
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
                _lastRecorded = key;
                CancelPending();
                return;
            }
            if (key is null || key == _lastRecorded)
            {
                CancelPending();
                return;
            }
            if (key == _pending) return; // simple refresh (rates, sparklines): the wait goes on

            _pending = key;
            if (_timer is null) _timer = _time.CreateTimer(OnStable, null, ConversionTracker.StableDelay, Timeout.InfiniteTimeSpan);
            else _timer.Change(ConversionTracker.StableDelay, Timeout.InfiniteTimeSpan);
        }
    }

    private void OnStable(object? state)
    {
        lock (_gate)
        {
            if (_disposed || _pending is not { } pending) return;
            _pending = null;
            _lastRecorded = pending;
        }

        // Timer thread: the board (and its state) belongs to the UI thread.
        if (_dispatcher is { HasThreadAccess: false } dispatcher)
        {
            if (!dispatcher.Post(RecordBoard)) System.Diagnostics.Debug.WriteLine("ConversionHistoryRecorder: UI queue closed, conversion not recorded.");
            return;
        }
        RecordBoard();
    }

    /// <summary>Records the board conversion now shown (UI thread).</summary>
    private void RecordBoard()
    {
        if (_disposed || !IsEnabled) return;
        if (ConversionRecords.FromBoard(_board.State, _time.GetUtcNow(), _culture()) is not { } record) return;
        LastWrite = AddAsync(record);
    }

    private async Task<bool> AddAsync(ConversionRecord record)
    {
        try
        {
            return await _history.AddAsync(record).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ObjectDisposedException)
        {
            System.Diagnostics.Debug.WriteLine($"ConversionHistoryRecorder: unable to record conversion: {ex.Message}");
            return false;
        }
    }

    private void CancelPending()
    {
        _pending = null;
        _timer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Conversion shown by <paramref name="state"/>, without the rates (a refresh is not a new conversion).</summary>
    private static BoardKey? KeyOf(BoardState state)
    {
        if (state.Error is not null || state.ErrorKind != BoardInputError.None) return null;
        if (state.Amount is not { } amount || amount == 0 || !double.IsFinite(amount)) return null;
        if (!state.Quotes.Any(q => q.Amount is not null)) return null;
        return new BoardKey(state.Source, amount, state.Selected, state.Driver.PinnedRow, state.Driver.PinnedAmount,
            state.Context.AsOf, state.Context.FeePercent);
    }

    private sealed record BoardKey(
        CurrencyCode Source, double Amount, CurrencyCode? Selected, CurrencyCode? PinnedRow, double? PinnedAmount,
        DateOnly? AsOf, double? FeePercent);
}
