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

    public SourceCardViewModel(IBoardController board, CopyFeedbackViewModel copy, IAppTexts texts)
    {
        _board = board ?? throw new ArgumentNullException(nameof(board));
        _copy = copy ?? throw new ArgumentNullException(nameof(copy));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
    }

    /// <summary>Source currency.</summary>
    [ObservableProperty]
    public partial CurrencyCode Code { get; private set; }

    /// <summary>Accessible name of the input ("Amount in EUR").</summary>
    [ObservableProperty]
    public partial string AmountLabel { get; private set; } = string.Empty;

    /// <summary>Text of the amount input.</summary>
    [ObservableProperty]
    public partial string Text { get; private set; } = string.Empty;

    /// <summary>Interpreted source amount; null when the input is invalid.</summary>
    [ObservableProperty]
    public partial double? Amount { get; private set; }

    /// <summary>Error message ("Amount too high"); null when none.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorText { get; private set; }

    /// <summary>True when a row drives the amount (inline edit).</summary>
    [ObservableProperty]
    public partial bool IsDrivenByRow { get; private set; }

    /// <summary>True when an error is shown.</summary>
    public bool HasError => !string.IsNullOrEmpty(ErrorText);

    /// <summary>Text typed in the input (TextChanged): the source becomes the driver.</summary>
    public void UpdateText(string text)
    {
        text ??= string.Empty;
        Text = text;
        _board.SetSourceText(text);
    }

    /// <summary>Swaps the source and the selected currency.</summary>
    [RelayCommand]
    private void Swap() => _board.Swap();

    /// <summary>Copies the source amount, then "Copied".</summary>
    [RelayCommand]
    private void CopyAmount() => _copy.Copy(CopyTextBuilder.Amount(Amount, UserCulture.Current));

    /// <summary>Copies the source amount followed by its code, then "Copied".</summary>
    [RelayCommand]
    private void CopyAmountWithCode() => _copy.Copy(CopyTextBuilder.AmountWithCode(Amount, Code, UserCulture.Current));

    /// <summary>Projects <paramref name="state"/>.</summary>
    internal void Apply(BoardState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        Code = state.Source;
        AmountLabel = _texts.AmountIn(state.Source.Value);
        Amount = state.Amount;
        ErrorText = state.Error;
        IsDrivenByRow = !state.Driver.IsSource;

        string text = state.Driver.IsSource
            ? state.SourceText
            : AmountFormatter.Format(state.Amount, UserCulture.Current);
        // Same text: no assignment, so the caret of the input does not move.
        if (!string.Equals(Text, text, StringComparison.Ordinal)) Text = text;
    }
}
