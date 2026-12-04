using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Alerts;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Alerts;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// One alert of the "Rate alerts" list (Settings): summary ("EUR/USD above 1.1000"), status (Active, Off,
/// Reached on …), on/off switch, Edit and Delete. Actions are carried out by the owning <see cref="AlertsViewModel"/>.
/// </summary>
public sealed partial class AlertItemViewModel : ObservableObject
{
    private readonly AlertsViewModel _owner;
    private readonly IAppTexts _texts;
    private bool _applying;

    internal AlertItemViewModel(AlertsViewModel owner, RateAlert alert, IAppTexts texts, CultureInfo culture)
    {
        _owner = owner;
        _texts = texts;
        Id = alert.Id;
        Apply(alert, culture);
    }

    /// <summary>Id of the alert.</summary>
    public Guid Id { get; }

    /// <summary>Alert as last read.</summary>
    [ObservableProperty]
    public partial RateAlert Alert { get; private set; }

    /// <summary>"EUR/USD above 1.1000".</summary>
    [ObservableProperty]
    public partial string Summary { get; private set; } = string.Empty;

    /// <summary>"Active", "Off" or "Reached on 01/12/2026 10:42".</summary>
    [ObservableProperty]
    public partial string StatusText { get; private set; } = string.Empty;

    /// <summary>
    /// State of the switch. Setting it (two-way binding of the ToggleSwitch) turns the alert on or off
    /// through <see cref="AlertsViewModel.SetEnabledAsync"/>.
    /// </summary>
    [ObservableProperty]
    public partial bool IsEnabled { get; set; }

    /// <summary>Accessible name of the item ("EUR/USD above 1.1000, Active").</summary>
    [ObservableProperty]
    public partial string AccessibleName { get; private set; } = string.Empty;

    /// <summary>Accessible name of the Edit button.</summary>
    [ObservableProperty]
    public partial string EditName { get; private set; } = string.Empty;

    /// <summary>Accessible name of the Delete button.</summary>
    [ObservableProperty]
    public partial string DeleteName { get; private set; } = string.Empty;

    /// <summary>Accessible name of the switch.</summary>
    [ObservableProperty]
    public partial string ToggleName { get; private set; } = string.Empty;

    /// <summary>Edit button: opens the editor on this alert.</summary>
    [RelayCommand]
    private void Edit() => _owner.BeginEdit(this);

    /// <summary>Delete button.</summary>
    [RelayCommand]
    private Task DeleteAsync() => _owner.DeleteAsync(this);

    partial void OnIsEnabledChanged(bool value)
    {
        if (_applying) return;
        _ = _owner.SetEnabledAsync(this, value);
    }

    /// <summary>Updates the item from <paramref name="alert"/> (same Id) without calling the owner back.</summary>
    internal void Apply(RateAlert alert, CultureInfo culture)
    {
        _applying = true;
        try
        {
            Alert = alert;
            IsEnabled = alert.IsEnabled;
            Summary = SummaryOf(alert, _texts, culture);
            StatusText = StatusOf(alert, _texts, culture);
            AccessibleName = _texts.AlertItemName(Summary, StatusText);
            EditName = _texts.AlertEditName(Summary);
            DeleteName = _texts.AlertDeleteName(Summary);
            ToggleName = _texts.AlertToggleName(Summary);
        }
        finally
        {
            _applying = false;
        }
    }

    /// <summary>"EUR/USD above 1.1000".</summary>
    internal static string SummaryOf(RateAlert alert, IAppTexts texts, CultureInfo culture)
    {
        string pair = AlertNotificationComposer.Pair(alert.Base, alert.Quote);
        string threshold = AmountFormatter.FormatRate(alert.Threshold, culture);
        return alert.Direction == AlertDirection.Below
            ? texts.AlertSummaryBelow(pair, threshold)
            : texts.AlertSummaryAbove(pair, threshold);
    }

    /// <summary>
    /// Active when enabled; "Reached on …" (local time) for a one-shot alert turned off by its trigger;
    /// Off otherwise.
    /// </summary>
    internal static string StatusOf(RateAlert alert, IAppTexts texts, CultureInfo culture)
    {
        if (alert.IsEnabled) return texts.AlertStatusActive;
        if (!alert.Rearm && alert.LastTriggeredUtc is { } reached)
            return texts.AlertStatusReached(FormatReached(reached, culture));
        return texts.AlertStatusOff;
    }

    /// <summary>Local short date and time of a trigger.</summary>
    internal static string FormatReached(DateTime reachedUtc, CultureInfo culture)
    {
        var utc = DateTime.SpecifyKind(reachedUtc, DateTimeKind.Utc);
        return utc.ToLocalTime().ToString("g", culture);
    }
}
