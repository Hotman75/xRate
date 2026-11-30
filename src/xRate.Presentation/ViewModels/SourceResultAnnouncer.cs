using System.Globalization;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Live announcement of the result after typing in the source (v1.1 parity, "100 EUR equals 110 USD"),
/// once typing pauses for <see cref="Pause"/>: no announcement per keystroke.
/// Typing = the source drives the amount and its text changed, source currency unchanged
/// (Swap, Reset default and row edits are not announced here).
/// Target: the selected favorite, otherwise the first one (same rule as the chart and the default pair).
/// </summary>
internal sealed class SourceResultAnnouncer : IDisposable
{
    /// <summary>Pause after the last keystroke before announcing.</summary>
    public static readonly TimeSpan Pause = TimeSpan.FromSeconds(1);

    private readonly Func<BoardState> _state;
    private readonly IAnnouncer _announcer;
    private readonly IUiDispatcher _dispatcher;
    private readonly IAppTexts _texts;
    private readonly TimeProvider _time;
    private readonly ITimer _timer;
    private BoardState _last;
    private bool _pending;
    private DateTimeOffset _dueAt;
    private bool _disposed;

    public SourceResultAnnouncer(
        BoardState initial, Func<BoardState> state, IAnnouncer announcer, IUiDispatcher dispatcher, IAppTexts texts, TimeProvider time)
    {
        _last = initial ?? throw new ArgumentNullException(nameof(initial));
        _state = state ?? throw new ArgumentNullException(nameof(state));
        _announcer = announcer ?? throw new ArgumentNullException(nameof(announcer));
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _timer = _time.CreateTimer(_ => OnTimer(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Announcement waiting for the pause.</summary>
    public bool IsPending => _pending;

    /// <summary>New board state (UI thread): (re)starts the pause after typing, cancels it otherwise.</summary>
    public void Observe(BoardState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (_disposed) return;
        var previous = _last;
        _last = state;

        if (state.Source != previous.Source || !state.Driver.IsSource)
        {
            Cancel();
            return;
        }

        if (string.Equals(state.SourceText, previous.SourceText, StringComparison.Ordinal)) return;

        _pending = true;
        _dueAt = _time.GetUtcNow() + Pause;
        _timer.Change(Pause, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Drops the pending announcement.</summary>
    public void Cancel()
    {
        _pending = false;
        if (!_disposed) _timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _pending = false;
        _timer.Dispose();
    }

    // Timer thread: back to the UI thread before reading the state.
    private void OnTimer()
    {
        if (_disposed) return;
        _dispatcher.Post(Flush);
    }

    private void Flush()
    {
        if (_disposed || !_pending) return;
        // A keystroke arrived after this timer fired: its own pause will announce.
        if (_time.GetUtcNow() < _dueAt) return;
        _pending = false;

        if (MessageFor(_state(), _texts, UserCulture.Current) is { } message) _announcer.Announce(message);
    }

    /// <summary>"{amount} {source} equals {amount} {target}" ; null without valid amount or target.</summary>
    internal static string? MessageFor(BoardState state, IAppTexts texts, CultureInfo culture)
    {
        if (!state.Driver.IsSource || state.Error is not null || state.Amount is not { } amount) return null;

        CurrencyCode? targetCode = state.Selected ?? (state.Quotes.Count > 0 ? state.Quotes[0].Currency.Code : null);
        if (targetCode is not { } code || code == state.Source) return null;

        double? converted = null;
        foreach (var quote in state.Quotes)
        {
            if (quote.Currency.Code == code)
            {
                converted = quote.Amount;
                break;
            }
        }
        if (converted is null) return null;

        return texts.AmountEquals(
            AmountFormatter.FormatCompact(amount, culture), state.Source.Value,
            AmountFormatter.FormatCompact(converted, culture), code.Value);
    }
}
