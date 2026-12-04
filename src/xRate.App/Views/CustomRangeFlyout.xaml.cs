using System;
using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using xRate.App.Controls;
using xRate.Core.History;
using xRate.Presentation.ViewModels;

namespace xRate.App.Views;

/// <summary>
/// Free range editor of the chart card (phase 7b §2.6, T21): From / To pickers bounded to
/// <see cref="ChartViewModel.MinDate"/> … <see cref="ChartViewModel.Today"/>, validation message, « Apply »
/// (<see cref="ChartViewModel.ApplyCustomRangeCommand"/>). The owner calls <see cref="PrepareDates"/> before opening it
/// and closes its flyout on <see cref="Applied"/>. The dates are written to <see cref="ChartViewModel.CustomFrom"/> /
/// <see cref="ChartViewModel.CustomTo"/> as they change (read back when the ViewModel changes them).
/// </summary>
public sealed partial class CustomRangeFlyout : UserControl
{
    private ChartViewModel? _viewModel;
    private bool _syncing;

    public CustomRangeFlyout()
    {
        InitializeComponent();
    }

    /// <summary>Raised after « Apply » showed the free range (the owner closes the flyout).</summary>
    public event EventHandler? Applied;

    /// <summary>Chart ViewModel, bound with compiled x:Bind.</summary>
    public ChartViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            if (ReferenceEquals(_viewModel, value)) return;
            if (_viewModel is not null) _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel = value;
            if (_viewModel is not null) _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            Bindings?.Update();
            SyncPickers();
        }
    }

    /// <summary>
    /// Dates at opening: the free range shown, otherwise the preset range shown (From = its start, To = today).
    /// Also refreshes the bounds (today may have changed since the last opening).
    /// </summary>
    public void PrepareDates()
    {
        if (_viewModel is not { } vm) return;
        DateOnly today = vm.Today;
        if (vm.IsCustomRange && vm.AppliedFrom is { } from && vm.AppliedTo is { } to)
        {
            vm.CustomFrom = from;
            vm.CustomTo = to;
        }
        else
        {
            vm.CustomFrom = vm.Range.From(today);
            vm.CustomTo = today;
        }
        SyncPickers();
    }

    /// <summary>Focus on « From » (flyout opened).</summary>
    public void FocusFirst() => FromPicker.Focus(FocusState.Programmatic);

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ChartViewModel.CustomFrom) or nameof(ChartViewModel.CustomTo) || string.IsNullOrEmpty(e.PropertyName))
            SyncPickers();
    }

    private void SyncPickers()
    {
        _syncing = true;
        try
        {
            if (_viewModel is { } vm)
            {
                DateTimeOffset min = CalendarDates.ToPicker(ChartViewModel.MinDate);
                DateTimeOffset max = CalendarDates.ToPicker(vm.Today);
                FromPicker.MinDate = min;
                FromPicker.MaxDate = max;
                ToPicker.MinDate = min;
                ToPicker.MaxDate = max;
            }
            FromPicker.Date = CalendarDates.ToPicker(_viewModel?.CustomFrom);
            ToPicker.Date = CalendarDates.ToPicker(_viewModel?.CustomTo);
        }
        finally
        {
            _syncing = false;
        }
    }

    private void OnFromDateChanged(CalendarDatePicker sender, CalendarDatePickerDateChangedEventArgs args)
    {
        if (_syncing || _viewModel is null) return;
        _viewModel.CustomFrom = CalendarDates.FromPicker(sender.Date);
    }

    private void OnToDateChanged(CalendarDatePicker sender, CalendarDatePickerDateChangedEventArgs args)
    {
        if (_syncing || _viewModel is null) return;
        _viewModel.CustomTo = CalendarDates.FromPicker(sender.Date);
    }

    private void OnApplyClick(object sender, RoutedEventArgs e)
    {
        if (_viewModel?.ApplyCustomRangeCommand is not { } command || !command.CanExecute(null)) return;
        command.Execute(null); // async: loads the series; the flyout can close right away
        Applied?.Invoke(this, EventArgs.Empty);
    }

    // ---------- x:Bind functions ----------

    /// <summary>Error line: shown only with a message.</summary>
    internal static Visibility VisibleIfText(string? text) =>
        string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
}
