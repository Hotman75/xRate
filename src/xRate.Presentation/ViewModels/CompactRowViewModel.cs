using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Board;
using xRate.Core.Currencies;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// One favorite in the compact window: converted amount and rate (read only).
/// The copy goes through the owning <see cref="CompactViewModel"/> ("Copied" feedback).
/// </summary>
public sealed partial class CompactRowViewModel : ObservableObject
{
    private readonly CompactViewModel _owner;

    internal CompactRowViewModel(CompactViewModel owner, FavoriteQuote quote, bool isTarget, CultureInfo culture)
    {
        _owner = owner;
        Code = quote.Currency.Code;
        IsTarget = isTarget;
        Apply(quote, culture);
    }

    /// <summary>Currency code of the row.</summary>
    public CurrencyCode Code { get; }

    /// <summary>Currency (name, symbol, kind).</summary>
    [ObservableProperty]
    public partial CurrencyInfo Currency { get; private set; }

    /// <summary>Converted amount; null when unknown.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CopyAmountCommand))]
    public partial double? Amount { get; private set; }

    /// <summary>1 source = rate × this currency; null when unknown.</summary>
    [ObservableProperty]
    public partial double? Rate { get; private set; }

    /// <summary>Displayed amount ("1 371,13", "—").</summary>
    [ObservableProperty]
    public partial string AmountText { get; private set; } = string.Empty;

    /// <summary>Displayed rate ("1,0969", "—").</summary>
    [ObservableProperty]
    public partial string RateText { get; private set; } = string.Empty;

    /// <summary>True for the main line (target favorite, <see cref="Board.BoardTarget"/>).</summary>
    public bool IsTarget { get; }

    /// <summary>Copies the converted amount, then "Copied"; disabled when unknown.</summary>
    [RelayCommand(CanExecute = nameof(CanCopyAmount))]
    private void CopyAmount() => _owner.CopyAmount(Amount);

    private bool CanCopyAmount() => Amount is not null;

    /// <summary>Projects <paramref name="quote"/>.</summary>
    internal void Apply(FavoriteQuote quote, CultureInfo culture)
    {
        Currency = quote.Currency;
        Amount = quote.Amount;
        Rate = quote.Rate;
        AmountText = AmountFormatter.Format(quote.Amount, culture);
        RateText = AmountFormatter.FormatRate(quote.Rate, culture);
    }
}
