using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Board;
using xRate.Core.Charting;
using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Settings;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// One favorite row: converted amount, rate, 7-day change, selection and inline amount editing.
/// Editing and copies are handled by the owning <see cref="FavoritesViewModel"/> (single driver rule).
/// </summary>
public sealed partial class FavoriteRowViewModel : ObservableObject
{
    private readonly FavoritesViewModel _owner;

    internal FavoriteRowViewModel(FavoritesViewModel owner, FavoriteQuote quote, string editLabel, CultureInfo culture)
    {
        _owner = owner;
        Code = quote.Currency.Code;
        EditLabel = editLabel;
        Apply(quote, culture);
    }

    /// <summary>Currency code of the row.</summary>
    public CurrencyCode Code { get; }

    /// <summary>Accessible name of the edit field ("Amount in USD").</summary>
    public string EditLabel { get; }

    /// <summary>Currency (name, symbol, kind).</summary>
    [ObservableProperty]
    public partial CurrencyInfo Currency { get; private set; }

    /// <summary>Converted amount; null when unknown.</summary>
    [ObservableProperty]
    public partial double? Amount { get; private set; }

    /// <summary>1 source = rate × this currency; null when unknown.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditable))]
    [NotifyCanExecuteChangedFor(nameof(BeginEditCommand))]
    public partial double? Rate { get; private set; }

    /// <summary>Change over <see cref="ChangePeriod"/> (7 days by default) in percent; null when unknown.</summary>
    [ObservableProperty]
    public partial double? ChangePercent { get; private set; }

    /// <summary>Period of <see cref="ChangePercent"/> and <see cref="Sparkline"/> (Settings, "Trend period").</summary>
    [ObservableProperty]
    public partial TrendPeriod ChangePeriod { get; private set; }

    /// <summary>Series of <see cref="ChangePeriod"/> (7 days by default); null when unavailable.</summary>
    [ObservableProperty]
    public partial RateSeries? Sparkline { get; private set; }

    /// <summary>Displayed amount ("1 371,13", "—").</summary>
    [ObservableProperty]
    public partial string AmountText { get; private set; } = string.Empty;

    /// <summary>Displayed rate ("1,0969", "—").</summary>
    [ObservableProperty]
    public partial string RateText { get; private set; } = string.Empty;

    /// <summary>Displayed change without sign ("0,4 %"); empty when unknown.</summary>
    [ObservableProperty]
    public partial string ChangeText { get; private set; } = string.Empty;

    /// <summary>Direction of the ▲▼ badge.</summary>
    [ObservableProperty]
    public partial TrendDirection Trend { get; private set; }

    /// <summary>True for the selected row (pair of the chart).</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; internal set; }

    /// <summary>True while the amount is edited in the row.</summary>
    [ObservableProperty]
    public partial bool IsEditing { get; internal set; }

    /// <summary>Text of the edit field.</summary>
    [ObservableProperty]
    public partial string EditText { get; internal set; } = string.Empty;

    /// <summary>True when Enter was pressed on an invalid text (row stays in edit mode).</summary>
    [ObservableProperty]
    public partial bool HasEditError { get; internal set; }

    /// <summary>True when the whole text must be selected when the field appears (false after a typed digit).</summary>
    [ObservableProperty]
    public partial bool SelectAllOnEdit { get; internal set; }

    /// <summary>True when the 7-day mini curve is shown (copy of <see cref="FavoritesViewModel.ShowSparklines"/>).</summary>
    [ObservableProperty]
    public partial bool ShowSparkline { get; internal set; } = true;

    /// <summary>False on the first row ("Move up" disabled).</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(MoveUpCommand))]
    public partial bool CanMoveUp { get; private set; }

    /// <summary>False on the last row ("Move down" disabled).</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(MoveDownCommand))]
    public partial bool CanMoveDown { get; private set; }

    /// <summary>False for a row without rate ("—"): not editable.</summary>
    public bool IsEditable => Rate is not null;

    /// <summary>Text typed in the field (TextChanged): recalculates the board when valid.</summary>
    public void UpdateEditText(string text) => _owner.UpdateEditText(this, text);

    /// <summary>The field lost focus: validates when valid and modified, otherwise cancels.</summary>
    public void LoseFocus() => _owner.LoseFocus(this);

    /// <summary>Click / tap on the amount: edits when the row is already selected, otherwise selects it.</summary>
    public void TapAmount() => _owner.TapAmount(this);

    /// <summary>Selects the row.</summary>
    [RelayCommand]
    private void Select() => _owner.Select(this);

    /// <summary>Starts editing (F2, Enter, double-click, menu); <paramref name="initialText"/> replaces the text (typed digit).</summary>
    [RelayCommand(CanExecute = nameof(IsEditable))]
    private void BeginEdit(string? initialText) => _owner.BeginEdit(this, initialText);

    /// <summary>Enter: validates (stays in edit mode with an error when the text is invalid).</summary>
    [RelayCommand]
    private void CommitEdit() => _owner.CommitEdit(this);

    /// <summary>Escape: restores the board as it was when editing started.</summary>
    [RelayCommand]
    private void CancelEdit() => _owner.CancelEdit(this);

    /// <summary>Copies the current amount.</summary>
    [RelayCommand]
    private void CopyAmount() => _owner.Copy(this, CopyKind.Amount);

    /// <summary>Copies the current amount followed by the code.</summary>
    [RelayCommand]
    private void CopyAmountWithCode() => _owner.Copy(this, CopyKind.AmountWithCode);

    /// <summary>Copies the rate.</summary>
    [RelayCommand]
    private void CopyRate() => _owner.Copy(this, CopyKind.Rate);

    /// <summary>Copies a dated receipt of the conversion (amounts, rate, fee, rates date and source).</summary>
    [RelayCommand]
    private void CopyReceipt() => _owner.CopyReceipt(this);

    /// <summary>Removes the currency from the favorites (menu, Delete); closes a temporary currency.</summary>
    [RelayCommand]
    private void Remove() => _owner.Remove(this);

    /// <summary>Moves the row one place up.</summary>
    [RelayCommand(CanExecute = nameof(CanMoveUp))]
    private void MoveUp() => _owner.MoveUp(this);

    /// <summary>Moves the row one place down.</summary>
    [RelayCommand(CanExecute = nameof(CanMoveDown))]
    private void MoveDown() => _owner.MoveDown(this);

    /// <summary>Position of the row in the list (enables Move up / Move down at the bounds).</summary>
    internal void SetPosition(int index, int count)
    {
        CanMoveUp = index > 0;
        CanMoveDown = index < count - 1;
    }

    /// <summary>Projects <paramref name="quote"/> (the edit text is never overwritten).</summary>
    internal void Apply(FavoriteQuote quote, CultureInfo culture)
    {
        Currency = quote.Currency;
        Amount = quote.Amount;
        Rate = quote.Rate;
        ChangePercent = quote.ChangePercent7d;
        ChangePeriod = quote.ChangePeriod;
        Sparkline = quote.Sparkline;
        AmountText = AmountFormatter.Format(quote.Amount, culture);
        RateText = AmountFormatter.FormatRate(quote.Rate, culture);
        ChangeText = ChangeFormatter.Format(quote.ChangePercent7d, culture);
        Trend = ChangeFormatter.DirectionOf(quote.ChangePercent7d);
        IsTemporary = quote.IsTemporary;
    }
}
