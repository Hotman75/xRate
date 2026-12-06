using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Rates.Adjustments;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// "Check your bank's fee" (under the fees): what the user really paid and received, compared live with the market
/// rate of the pair ("Bank rate 1 EUR = 1.0714 USD · 1.1% below market", "Market 1.0834 · costs you 1.27 EUR").
/// "Use as my fee" applies the markup, rounded to 0.1, as a custom fee when it is above 0. The currencies offered are
/// those of the board (source then quotes); the raw market rate (before fees and custom rates) is read from the shared
/// cache, or derived from the board's dated market rates (with <see cref="IHistoricalRates.TryGetCached"/> as a
/// fallback, never today's rate and no network call) when the board shows a past date (<see cref="BoardRateContext.AsOf"/>).
/// </summary>
public sealed partial class BankMarkupViewModel : ObservableObject, IDisposable
{
    private readonly IBoardController _board;
    private readonly Func<CurrencyCode, CurrencyCode, double?> _marketRate;
    private readonly IHistoricalRates? _historicalRates;
    private readonly Action<double> _applyFee;
    private readonly IAppTexts _texts;
    private readonly CultureInfo _culture;
    private bool _disposed;
    private (CurrencyCode Paid, CurrencyCode Received, DateOnly? AsOf)? _ratePair; // pair and date of _rate; null: to read again
    private double? _rate; // market rate of _ratePair, read once per pair and date until the board state changes

    /// <param name="board">Currencies offered (source and quotes) and active past date; a change of state recomputes the result.</param>
    /// <param name="marketRate">Latest raw market rate of 1 paid currency in the received currency, null when unknown.</param>
    /// <param name="applyFee">Sets a custom fee in percent (FeesViewModel.ApplyCustomPercent).</param>
    /// <param name="texts">App texts.</param>
    /// <param name="culture">Culture of the numbers (current culture by default).</param>
    /// <param name="historicalRates">
    /// Dated rates cache read via <see cref="IHistoricalRates.TryGetCached"/> when the board's own dated quotes cannot
    /// provide the pair (no network call); null = board quotes only.
    /// </param>
    public BankMarkupViewModel(
        IBoardController board,
        Func<CurrencyCode, CurrencyCode, double?> marketRate,
        Action<double> applyFee,
        IAppTexts texts,
        CultureInfo? culture = null,
        IHistoricalRates? historicalRates = null)
    {
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(marketRate);
        ArgumentNullException.ThrowIfNull(applyFee);
        ArgumentNullException.ThrowIfNull(texts);
        _board = board;
        _marketRate = marketRate;
        _historicalRates = historicalRates;
        _applyFee = applyFee;
        _texts = texts;
        _culture = culture ?? CultureInfo.CurrentCulture;

        Currencies = CurrenciesOf(_board.State);
        PaidCurrency = _board.State.Source.Value;
        ReceivedCurrency = DefaultReceived(_board.State, PaidCurrency);
        Recompute();
        _board.StateChanged += OnBoardStateChanged;
    }

    /// <summary>Codes offered in both lists (board source then quotes, without duplicates).</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> Currencies { get; private set; } = [];

    /// <summary>Amount paid (NaN = empty NumberBox).</summary>
    [ObservableProperty]
    public partial double PaidAmount { get; set; } = double.NaN;

    /// <summary>Amount received (NaN = empty NumberBox).</summary>
    [ObservableProperty]
    public partial double ReceivedAmount { get; set; } = double.NaN;

    /// <summary>Code of the currency paid.</summary>
    [ObservableProperty]
    public partial string PaidCurrency { get; set; } = string.Empty;

    /// <summary>Code of the currency received.</summary>
    [ObservableProperty]
    public partial string ReceivedCurrency { get; set; } = string.Empty;

    /// <summary>Markup computed, null while the input is incomplete or the market rate unknown.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResult), nameof(CanApply))]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    public partial BankMarkup? Result { get; private set; }

    /// <summary>"Bank rate 1 EUR = 1.0714 USD · 1.1% below market" (empty without result).</summary>
    [ObservableProperty]
    public partial string ResultText { get; private set; } = string.Empty;

    /// <summary>"Market 1.0834 · costs you 1.27 EUR" (empty without result).</summary>
    [ObservableProperty]
    public partial string DetailText { get; private set; } = string.Empty;

    /// <summary>Hint before both amounts are entered, "No market rate…" when the pair has no rate, empty with a result.</summary>
    [ObservableProperty]
    public partial string StatusText { get; private set; } = string.Empty;

    /// <summary>A result is shown.</summary>
    public bool HasResult => Result is not null;

    /// <summary>The markup found can become the fee (above 0 once rounded to 0.1).</summary>
    public bool CanApply => Result?.SuggestedFeePercent is not null;

    /// <summary>"Check your bank's fee".</summary>
    public string HeaderText => _texts.BankCheckHeader;

    /// <summary>"You paid".</summary>
    public string PaidLabelText => _texts.BankCheckPaid;

    /// <summary>"You received".</summary>
    public string ReceivedLabelText => _texts.BankCheckReceived;

    /// <summary>"Use as my fee".</summary>
    public string ApplyText => _texts.BankCheckApply;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _board.StateChanged -= OnBoardStateChanged;
    }

    /// <summary>Sets the markup, rounded to 0.1, as a custom fee.</summary>
    [RelayCommand(CanExecute = nameof(CanApply))]
    private void Apply()
    {
        if (Result?.SuggestedFeePercent is double percent) _applyFee(percent);
    }

    partial void OnPaidAmountChanged(double value) => Recompute();

    partial void OnReceivedAmountChanged(double value) => Recompute();

    partial void OnPaidCurrencyChanged(string value) => Recompute();

    partial void OnReceivedCurrencyChanged(string value) => Recompute();

    private void OnBoardStateChanged(object? sender, EventArgs e)
    {
        if (_disposed) return;
        // Rates may have been refreshed: the market rate is read again (once) by the next computation.
        _ratePair = null;
        BoardState state = _board.State;
        IReadOnlyList<string> currencies = CurrenciesOf(state);
        if (!currencies.SequenceEqual(Currencies))
        {
            // A currency removed from the board is replaced; one still listed stays selected.
            string paid = currencies.Contains(PaidCurrency) ? PaidCurrency : state.Source.Value;
            string received = currencies.Contains(ReceivedCurrency) && ReceivedCurrency != paid
                ? ReceivedCurrency
                : DefaultReceived(state, paid);
            Currencies = currencies;
            PaidCurrency = paid;
            ReceivedCurrency = received;
        }
        // Rates refreshed: the market rate may have changed.
        Recompute();
    }

    private void Recompute()
    {
        BankMarkup? markup = null;
        string status = _texts.BankCheckHint;
        if (IsAmount(PaidAmount) && IsAmount(ReceivedAmount)
            && CurrencyCode.TryParse(PaidCurrency, out CurrencyCode paid)
            && CurrencyCode.TryParse(ReceivedCurrency, out CurrencyCode received)
            && paid != received)
        {
            double? market = MarketRate(paid, received);
            markup = market is double rate
                ? BankMarkupCalculator.Compute(PaidAmount, paid, ReceivedAmount, received, rate)
                : null;
            status = markup is null ? _texts.BankCheckNoRate : string.Empty;
        }

        Result = markup;
        StatusText = status;
        ResultText = markup is null ? string.Empty : ResultOf(markup);
        DetailText = markup is null ? string.Empty : DetailOf(markup);
    }

    /// <summary>
    /// Raw market rate of the pair, read once per pair and date until <see cref="IBoardController.StateChanged"/>
    /// (rates refreshed or date changed): typing an amount reuses it. In dated mode (<see cref="BoardRateContext.AsOf"/>),
    /// returns null while dated rates are loading (<see cref="BoardRateContext.IsLoadingDated"/>) or unavailable, never
    /// falling back to today's rate.
    /// </summary>
    private double? MarketRate(CurrencyCode paid, CurrencyCode received)
    {
        BoardState state = _board.State;
        DateOnly? asOf = state.Context.AsOf;
        if (asOf is not null && state.Context.IsLoadingDated) return null;

        var key = (paid, received, asOf);
        if (_ratePair != key)
        {
            _rate = asOf is { } date
                ? DatedMarketRate(state, paid, received, date)
                : _marketRate(paid, received);
            _ratePair = key;
        }
        return _rate;
    }

    private double? DatedMarketRate(BoardState state, CurrencyCode paid, CurrencyCode received, DateOnly asOf) =>
        DatedRateFromBoard(state, paid, received) ?? DatedRateFromCache(paid, received, asOf);

    /// <summary>
    /// Derives the raw dated market rate of <paramref name="paid"/> → <paramref name="received"/> from the board's
    /// loaded <see cref="xRate.Core.Board.FavoriteQuote.MarketRate"/> values (direct, inverse or cross through the board source).
    /// </summary>
    private static double? DatedRateFromBoard(BoardState state, CurrencyCode paid, CurrencyCode received)
    {
        if (paid == state.Source) return BoardMarketRateOf(state, received);
        if (BoardMarketRateOf(state, paid) is not { } from) return null;
        if (received == state.Source)
        {
            double inverse = 1.0 / from;
            return IsValidRate(inverse) ? inverse : null;
        }
        if (BoardMarketRateOf(state, received) is not { } to) return null;
        double cross = to / from;
        return IsValidRate(cross) ? cross : null;
    }

    private static double? BoardMarketRateOf(BoardState state, CurrencyCode code)
    {
        foreach (var quote in state.Quotes)
        {
            if (quote.Currency.Code == code)
                return quote.MarketRate is { } rate && IsValidRate(rate) ? rate : null;
        }
        return null;
    }

    /// <summary>
    /// Fallback to <see cref="IHistoricalRates.TryGetCached"/> (direct or inverse, no network call) when the board's
    /// quotes cannot provide the dated pair.
    /// </summary>
    private double? DatedRateFromCache(CurrencyCode paid, CurrencyCode received, DateOnly asOf)
    {
        if (_historicalRates is null) return null;
        if (SafeTryGetCached(paid, received, asOf) is { } direct && IsValidRate(direct.Rate)) return direct.Rate;
        if (SafeTryGetCached(received, paid, asOf) is { } inverse && IsValidRate(inverse.Rate))
        {
            double rate = 1.0 / inverse.Rate;
            if (IsValidRate(rate)) return rate;
        }
        return null;
    }

    private HistoricalRate? SafeTryGetCached(CurrencyCode @base, CurrencyCode quote, DateOnly date)
    {
        try
        {
            return _historicalRates!.TryGetCached(@base, quote, date);
        }
#pragma warning disable CA1031 // A failing memory cache only means "not in memory".
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"BankMarkupViewModel: dated cache unavailable: {ex.Message}");
            return null;
        }
    }

    private static bool IsValidRate(double value) => double.IsFinite(value) && value > 0;

    private string ResultOf(BankMarkup markup)
    {
        string percent = BankMarkupFormatter.Percent(markup, _culture);
        string gap = markup.RoundedPercent switch
        {
            > 0 => _texts.BankCheckBelowMarket(percent),
            < 0 => _texts.BankCheckAboveMarket(percent),
            _ => _texts.BankCheckAtMarket,
        };
        return _texts.BankCheckRate(BankMarkupFormatter.BankRateLine(markup, _culture), gap);
    }

    private string DetailOf(BankMarkup markup)
    {
        string market = _texts.BankCheckMarket(BankMarkupFormatter.MarketRate(markup, _culture));
        if (markup.RoundedPercent == 0) return market;
        string cost = BankMarkupFormatter.Cost(markup, _culture);
        return $"{market} · {(markup.Cost > 0 ? _texts.BankCheckCost(cost) : _texts.BankCheckSaving(cost))}";
    }

    private static bool IsAmount(double value) => double.IsFinite(value) && value > 0;

    private static IReadOnlyList<string> CurrenciesOf(BoardState state)
    {
        var codes = new List<string> { state.Source.Value };
        foreach (var quote in state.Quotes)
        {
            string code = quote.Currency.Code.Value;
            if (!codes.Contains(code)) codes.Add(code);
        }
        return codes;
    }

    private static string DefaultReceived(BoardState state, string paid)
    {
        if (state.Selected is CurrencyCode selected && selected.Value != paid) return selected.Value;
        foreach (var quote in state.Quotes)
        {
            if (quote.Currency.Code.Value != paid) return quote.Currency.Code.Value;
        }
        return string.Empty;
    }
}
