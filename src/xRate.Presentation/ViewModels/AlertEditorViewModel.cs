using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Alerts;
using xRate.Core.Currencies;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Alert editor (flyout of a favorite, or inline in the "Rate alerts" section): pair, Above / Below, threshold
/// (prefilled with the current rate, read in the user's culture like a row amount), "Notify me every time".
/// Save / Delete go through the owning <see cref="AlertsViewModel"/>; <see cref="Closed"/> is raised when the
/// editor should close (saved, deleted or canceled).
/// </summary>
public sealed partial class AlertEditorViewModel : ObservableObject
{
    private readonly AlertsViewModel _owner;
    private readonly IAppTexts _texts;
    private readonly CultureInfo _culture;
    private bool _closed;

    internal AlertEditorViewModel(
        AlertsViewModel owner, IAppTexts texts, CultureInfo culture,
        CurrencyCode @base, CurrencyCode quote, double? currentRate, RateAlert? existing)
    {
        _owner = owner;
        _texts = texts;
        _culture = culture;
        Base = @base;
        Quote = quote;
        CurrentRate = currentRate is { } r && AlertEvaluator.IsValidRate(r) ? r : null;
        AlertId = existing?.Id;
        Title = texts.AlertEditorTitle(@base.Value, quote.Value);
        CurrentRateText = CurrentRate is { } rate
            ? texts.AlertCurrentRate(@base.Value, AmountFormatter.FormatRate(rate, culture), quote.Value)
            : string.Empty;

        IsAbove = existing is null || existing.Direction == AlertDirection.Above;
        Rearm = existing?.Rearm ?? false;
        ThresholdText = existing is not null
            ? RoundTripAmountFormatter.Format(existing.Threshold, culture)
            : AmountFormatter.FormatRatePlain(CurrentRate, culture) ?? string.Empty;
        Refresh();
    }

    /// <summary>Raised once when the editor should close (saved, deleted or canceled).</summary>
    public event EventHandler? Closed;

    /// <summary>Base currency (source).</summary>
    public CurrencyCode Base { get; }

    /// <summary>Quote currency.</summary>
    public CurrencyCode Quote { get; }

    /// <summary>Rate of 1 <see cref="Base"/> in <see cref="Quote"/> shown on screen; null when unknown.</summary>
    public double? CurrentRate { get; }

    /// <summary>Id of the edited alert; null when creating.</summary>
    public Guid? AlertId { get; }

    /// <summary>True when editing an existing alert (Delete available).</summary>
    public bool IsEditing => AlertId is not null;

    /// <summary>"Alert for EUR to USD".</summary>
    public string Title { get; }

    /// <summary>"Current rate: 1 EUR = 1.0969 USD"; empty when the rate is unknown.</summary>
    public string CurrentRateText { get; }

    /// <summary>True when <see cref="CurrentRateText"/> is shown.</summary>
    public bool HasCurrentRate => CurrentRateText.Length > 0;

    /// <summary>Above (true) or Below (false).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBelow))]
    public partial bool IsAbove { get; set; }

    /// <summary>Opposite of <see cref="IsAbove"/> (second radio button).</summary>
    public bool IsBelow
    {
        get => !IsAbove;
        set => IsAbove = !value;
    }

    /// <summary>Threshold as typed.</summary>
    [ObservableProperty]
    public partial string ThresholdText { get; set; } = string.Empty;

    /// <summary>"Notify me every time" (re-arms after each trigger) instead of one shot.</summary>
    [ObservableProperty]
    public partial bool Rearm { get; set; }

    /// <summary>Message shown when the threshold is already crossed by the current rate; empty otherwise.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHint))]
    public partial string HintText { get; private set; } = string.Empty;

    /// <summary>Error of the threshold or of the last save; empty when none.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string ErrorText { get; private set; } = string.Empty;

    /// <summary>True during Save or Delete.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSave))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(DeleteCommand))]
    public partial bool IsBusy { get; private set; }

    /// <summary>Threshold read from <see cref="ThresholdText"/>; null when empty or invalid.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSave))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial double? Threshold { get; private set; }

    /// <summary>True when <see cref="HintText"/> is shown.</summary>
    public bool HasHint => HintText.Length > 0;

    /// <summary>True when <see cref="ErrorText"/> is shown.</summary>
    public bool HasError => ErrorText.Length > 0;

    /// <summary>Valid threshold and nothing in progress.</summary>
    public bool CanSave => Threshold is not null && !IsBusy && !_closed;

    partial void OnIsAboveChanged(bool value) => Refresh();

    partial void OnThresholdTextChanged(string value) => Refresh();

    /// <summary>Re-reads the threshold, then the hint and the threshold error.</summary>
    private void Refresh()
    {
        Threshold = ParseThreshold(ThresholdText, _culture);
        ErrorText = Threshold is null && !string.IsNullOrWhiteSpace(ThresholdText) ? _texts.AlertErrorThreshold : string.Empty;

        if (Threshold is { } t && CurrentRate is { } rate)
        {
            bool crossed = IsAbove ? rate >= t : rate <= t;
            HintText = !crossed ? string.Empty : IsAbove ? _texts.AlertHintAlreadyAbove : _texts.AlertHintAlreadyBelow;
        }
        else
        {
            HintText = string.Empty;
        }
    }

    /// <summary>Threshold typed in <paramref name="culture"/> (same reader as a row amount); null unless finite and &gt; 0.</summary>
    internal static double? ParseThreshold(string? text, CultureInfo culture)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        double? value = AmountInputEvaluator.EvaluateRow(text, culture);
        return value is { } v && double.IsFinite(v) && v > 0 ? v : null;
    }

    /// <summary>Draft of what is entered; null when the threshold is invalid.</summary>
    internal AlertDraft? ToDraft() => Threshold is { } t
        ? new AlertDraft(Base.Value, Quote.Value, IsAbove ? AlertDirection.Above : AlertDirection.Below, t, Rearm)
        : null;

    /// <summary>Save: validates, writes (under the alerts lock), announces "Alert saved" and closes; shows the error otherwise.</summary>
    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        if (ToDraft() is not { } draft)
        {
            ErrorText = _texts.AlertErrorThreshold;
            return;
        }

        IsBusy = true;
        AlertValidationError? error;
        try
        {
            error = await _owner.SaveAsync(this, draft);
        }
        finally
        {
            IsBusy = false;
        }

        if (error == AlertValidationError.None)
        {
            Close();
            return;
        }
        ErrorText = error switch
        {
            AlertValidationError.TooManyAlerts => _texts.AlertErrorTooMany,
            AlertValidationError.SameCurrency => _texts.AlertErrorSameCurrency,
            AlertValidationError.InvalidThreshold => _texts.AlertErrorThreshold,
            _ => _texts.AlertErrorSaveFailed,
        };
    }

    private bool CanDelete() => IsEditing && !IsBusy && !_closed;

    /// <summary>Delete (editing only): deletes the alert, announces "Alert deleted" and closes.</summary>
    [RelayCommand(CanExecute = nameof(CanDelete))]
    private async Task DeleteAsync()
    {
        if (AlertId is not { } id) return;

        IsBusy = true;
        bool deleted;
        try
        {
            deleted = await _owner.DeleteByIdAsync(id);
        }
        finally
        {
            IsBusy = false;
        }

        if (deleted) Close();
        else ErrorText = _texts.AlertErrorSaveFailed;
    }

    /// <summary>Cancel / Escape / light dismiss: closes without writing.</summary>
    [RelayCommand]
    private void Cancel() => Close();

    private void Close()
    {
        if (_closed) return;
        _closed = true;
        OnPropertyChanged(nameof(CanSave));
        SaveCommand.NotifyCanExecuteChanged();
        DeleteCommand.NotifyCanExecuteChanged();
        Closed?.Invoke(this, EventArgs.Empty);
    }
}
