using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Source card: currency, amount input (expressions, symbols, "Amount too high"), Swap, copy.
/// When a row is pinned (inline edit), the input shows the calculated source amount, formatted.
/// </summary>
public sealed partial class SourceCardViewModel : ObservableObject
{
    private readonly IBoardController _board;
    private readonly CopyFeedbackViewModel _copy;
    private readonly IAppTexts _texts;
    private readonly ICurrencyCatalog? _catalog;

    public SourceCardViewModel(IBoardController board, CopyFeedbackViewModel copy, IAppTexts texts)
        : this(board, copy, texts, catalog: null)
    {
    }

    /// <param name="catalog">Name and symbol of the source currency; null: the code stands for the name.</param>
    public SourceCardViewModel(IBoardController board, CopyFeedbackViewModel copy, IAppTexts texts, ICurrencyCatalog? catalog)
    {
        _board = board ?? throw new ArgumentNullException(nameof(board));
        _copy = copy ?? throw new ArgumentNullException(nameof(copy));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _catalog = catalog;
    }

    /// <summary>Source currency.</summary>
    [ObservableProperty]
    public partial CurrencyCode Code { get; private set; }

    /// <summary>Source currency (code, name, symbol); the code stands for the name when the catalog does not know it.</summary>
    [ObservableProperty]
    public partial CurrencyInfo? Currency { get; private set; }

    /// <summary>Edited row driving the amount (pinned row); null when the source drives.</summary>
    [ObservableProperty]
    public partial CurrencyCode? DriverCode { get; private set; }

    /// <summary>"from USD" when a row drives the amount; empty otherwise.</summary>
    [ObservableProperty]
    public partial string DriverText { get; private set; } = string.Empty;

    /// <summary>Accessible name of the input ("Amount in EUR").</summary>
    [ObservableProperty]
    public partial string AmountLabel { get; private set; } = string.Empty;

    /// <summary>Text of the amount input.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasText))]
    public partial string Text { get; private set; } = string.Empty;

    /// <summary>True when there is something to clear (✕ button shown).</summary>
    public bool HasText => Text.Length > 0;

    /// <summary>Interpreted source amount; null when the input is invalid.</summary>
    [ObservableProperty]
    public partial double? Amount { get; private set; }

    /// <summary>"= 190.00" when the amount is computed from the text (the multi-currency total has its own line); empty otherwise.</summary>
    [ObservableProperty]
    public partial string ComputedAmountText { get; private set; } = string.Empty;

    /// <summary>Accessible name of <see cref="ComputedAmountText"/> ("Result: 190.00 EUR"); empty otherwise.</summary>
    [ObservableProperty]
    public partial string ComputedAmountLabel { get; private set; } = string.Empty;

    /// <summary>Error message ("Amount too high", "Can't divide by zero"); null when none.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorText { get; private set; }

    /// <summary>True when a row drives the amount (inline edit).</summary>
    [ObservableProperty]
    public partial bool IsDrivenByRow { get; private set; }

    /// <summary>True when an error is shown.</summary>
    public bool HasError => !string.IsNullOrEmpty(ErrorText);

    /// <summary>
    /// Target favorite of "Copy converted" and "Copy rate" (same rule as the chart and the default pair, <see cref="BoardTarget"/>):
    /// the selected favorite, otherwise the first; null without favorite.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedQuote))]
    public partial CurrencyCode? SelectedCode { get; private set; }

    /// <summary>Converted amount of the target favorite; null when unknown.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CopyConvertedCommand))]
    public partial double? ConvertedAmount { get; private set; }

    /// <summary>Rate source → target favorite; null when unknown.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CopyRateCommand))]
    public partial double? SelectedRate { get; private set; }

    /// <summary>Label of "Copy converted": "Copy amount in USD"; empty without a target.</summary>
    [ObservableProperty]
    public partial string CopyConvertedText { get; private set; } = string.Empty;

    /// <summary>True when there is a target favorite ("Copy converted" and "Copy rate" are shown).</summary>
    public bool HasSelectedQuote => SelectedCode is not null;

    /// <summary>Text typed in the input (TextChanged): the source becomes the driver.</summary>
    public void UpdateText(string text)
    {
        text ??= string.Empty;
        Text = text;
        _board.SetSourceText(text);
    }

    /// <summary>Empties the input in one go (✕ button, Escape), like the C key of a calculator; the currencies stay.</summary>
    public void ClearText()
    {
        Clearing?.Invoke(this, EventArgs.Empty);
        UpdateText(string.Empty);
    }

    /// <summary>Raised just before <see cref="ClearText"/> empties the input: a row edit in progress must end first.</summary>
    public event EventHandler? Clearing;

    /// <summary>
    /// Changes the source currency. Choosing the current source does nothing.
    /// Same code as the currency picker (<see cref="CurrencyPickerSession"/>, through <see cref="SourceChange"/>).
    /// </summary>
    [RelayCommand]
    public void ChangeSource(CurrencyCode code) => SourceChange.Apply(_board, code);

    /// <summary>Swaps the source and the selected currency.</summary>
    [RelayCommand]
    private void Swap() => _board.Swap();

    /// <summary>Copies the source amount, then "Copied".</summary>
    [RelayCommand]
    private void CopyAmount() => _copy.Copy(CopyTextBuilder.Amount(Amount, _copy.Culture));

    /// <summary>Copies the source amount followed by its code, then "Copied".</summary>
    [RelayCommand]
    private void CopyAmountWithCode() => _copy.Copy(CopyTextBuilder.AmountWithCode(Amount, Code, _copy.Culture));

    /// <summary>Copies the converted amount of the target favorite, then "Copied"; disabled when unknown.</summary>
    [RelayCommand(CanExecute = nameof(CanCopyConverted))]
    private void CopyConverted() => _copy.Copy(CopyTextBuilder.Amount(ConvertedAmount, _copy.Culture));

    /// <summary>Copies the rate source → target favorite, then "Copied"; disabled when unknown.</summary>
    [RelayCommand(CanExecute = nameof(CanCopyRate))]
    private void CopyRate() => _copy.Copy(CopyTextBuilder.Rate(SelectedRate, _copy.Culture));

    private bool CanCopyConverted() => ConvertedAmount is not null;

    private bool CanCopyRate() => SelectedRate is not null;

    /// <summary>Projects <paramref name="state"/>.</summary>
    internal void Apply(BoardState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        Code = state.Source;
        if (Currency?.Code != state.Source) Currency = ResolveCurrency(state.Source);
        AmountLabel = _texts.AmountIn(state.Source.Value);
        Amount = state.Amount;
        ErrorText = ErrorOf(state);
        // Multi-currency total: already detailed under the amount (Query).
        bool showsComputed = state.IsComputed && state.Query is null;
        ComputedAmountText = showsComputed ? ComputedAmountFormatter.Text(state, UserCulture.Current) : string.Empty;
        ComputedAmountLabel = showsComputed ? ComputedAmountFormatter.Label(state, UserCulture.Current, _texts) : string.Empty;
        IsDrivenByRow = !state.Driver.IsSource;
        DriverCode = state.Driver.PinnedRow;
        DriverText = state.Driver.PinnedRow is { } pinned ? _texts.FromCode(pinned.Value) : string.Empty;
        ApplySelection(state);
        ApplyRateContext(state);

        string text = state.Driver.IsSource
            ? state.SourceText
            : AmountFormatter.Format(state.Amount, UserCulture.Current);
        // Same text: no assignment, so the caret of the input does not move.
        if (!string.Equals(Text, text, StringComparison.Ordinal)) Text = text;
    }

    /// <summary>Target favorite and its quote (amount, rate) for the copy items of the "…" menu.</summary>
    private void ApplySelection(BoardState state)
    {
        var quote = BoardTarget.QuoteOf(state);
        SelectedCode = quote?.Currency.Code;
        ConvertedAmount = quote?.Amount;
        SelectedRate = quote?.Rate;
        CopyConvertedText = quote is null ? string.Empty : _texts.CopyAmountIn(quote.Currency.Code.Value);
    }

    private CurrencyInfo ResolveCurrency(CurrencyCode code) =>
        _catalog is not null && _catalog.TryGet(code.Value, out var info) && info is not null
            ? info
            : new CurrencyInfo(code, code.Value, CurrencyKind.Fiat, null);

    /// <summary>Message of the error reported by the controller, localized by cause ("Can't divide by zero"…).</summary>
    private string? ErrorOf(BoardState state) => SourceInputErrors.MessageOf(state, _texts);
}
