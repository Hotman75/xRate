using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Board;
using xRate.Core.Charting;
using xRate.Core.Currencies;
using xRate.Core.Settings;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// One displayed currency (temporary or favorite) in the compact window list: converted amount, rate and 7-day change
/// (read only); <see cref="IsTarget"/> marks the target currency (selected, otherwise the first).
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
    [NotifyPropertyChangedFor(nameof(AccessibleName))]
    public partial string AmountText { get; private set; } = string.Empty;

    /// <summary>Displayed rate ("1,0969", "—").</summary>
    [ObservableProperty]
    public partial string RateText { get; private set; } = string.Empty;

    /// <summary>7-day change without sign ("0,4 %"); empty when unknown.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AccessibleName))]
    public partial string ChangeText { get; private set; } = string.Empty;

    /// <summary>Direction of the 7-day change (▲▼ badge and color).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AccessibleName))]
    public partial TrendDirection Trend { get; private set; }

    /// <summary>Period of the change (Settings, "Trend period"; 7 days by default).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AccessibleName))]
    public partial TrendPeriod ChangePeriod { get; private set; }

    /// <summary>True for the target currency (<see cref="Board.BoardTarget"/>: selected, otherwise the first): highlighted.</summary>
    [ObservableProperty]
    public partial bool IsTarget { get; internal set; }

    /// <summary>Accessible name of the row: "83,50 GBP" (data), then the change ("down 0,2 % over 1 week") when known.</summary>
    public string AccessibleName
    {
        get
        {
            string code = Code.Value ?? string.Empty;
            string value = string.IsNullOrEmpty(AmountText) ? code : $"{AmountText} {code}";
            if (string.IsNullOrEmpty(ChangeText)) return value;
            var texts = _owner.Texts;
            return $"{value}, {texts.TrendChangeOver(texts.ChangeAccessible(Trend, ChangeText), ChangePeriod)}";
        }
    }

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
        ChangeText = ChangeFormatter.Format(quote.ChangePercent7d, culture);
        Trend = ChangeFormatter.DirectionOf(quote.ChangePercent7d);
        ChangePeriod = quote.ChangePeriod;
    }
}
