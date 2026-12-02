using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using xRate.App.Controls;
using xRate.Presentation.ViewModels;

namespace xRate.App.Views;

/// <summary>
/// Custom rate editor of a pair (phase 7b §2, T19), content of a Flyout opened by « Set custom rate… » of a favorite.
/// The owner creates a <see cref="CustomRateViewModel"/> for the pair, assigns <see cref="ViewModel"/>, shows the Flyout,
/// calls <see cref="FocusRate"/> on Opened and hides the Flyout on <see cref="Completed"/> (rate saved or removed).
/// Enter saves when <see cref="CustomRateViewModel.CanSave"/>.
/// </summary>
public sealed partial class CustomRateFlyout : UserControl
{
    private CustomRateViewModel? _viewModel;

    public CustomRateFlyout()
    {
        InitializeComponent();
        // Phase 8 (8.4): rate in the culture of the numbers, "1,5" and "1.5" accepted, no 0.001 rounding.
        RateBox.NumberFormatter = new CultureNumberFormatter();
        // handledEventsToo: the NumberBox handles Enter itself (commits the text typed) before us.
        RateBox.AddHandler(KeyDownEvent, new KeyEventHandler(OnRateKeyDown), true);
    }

    /// <summary>Raised after « Save » or « Use market rate » succeeded (close the Flyout).</summary>
    public event EventHandler? Completed;

    /// <summary>ViewModel bound with compiled x:Bind.</summary>
    public CustomRateViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            if (ReferenceEquals(_viewModel, value)) return;
            _viewModel = value;
            Bindings?.Update();
        }
    }

    /// <summary>Focus on the rate box (Flyout just opened).</summary>
    public void FocusRate() => RateBox.Focus(FocusState.Programmatic);

    private async void OnSaveClick(object sender, RoutedEventArgs e) => await SaveAsync();

    private async void OnRateKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter) return;
        e.Handled = true;
        await SaveAsync();
    }

    private async void OnUseMarketClick(object sender, RoutedEventArgs e)
    {
        if (_viewModel is null) return;
        if (await RunAsync(_viewModel.UseMarketRateCommand)) Completed?.Invoke(this, EventArgs.Empty);
    }

    private async Task SaveAsync()
    {
        if (_viewModel is null) return;
        // The value committed by the NumberBox may not have reached the ViewModel yet through the binding.
        double typed = RateBox.Value;
        if (!double.IsNaN(typed) && typed != _viewModel.Rate) _viewModel.Rate = typed;
        if (await RunAsync(_viewModel.SaveCommand)) Completed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Runs a <c>Task&lt;bool&gt;</c> command; true when it ran and returned true.</summary>
    private static async Task<bool> RunAsync(IAsyncRelayCommand command)
    {
        if (!command.CanExecute(null)) return false;
        await command.ExecuteAsync(null);
        return command.ExecutionTask is Task<bool> { IsCompletedSuccessfully: true } done && done.Result;
    }

    // ---------- x:Bind functions ----------

    /// <summary>Menu text « Set custom rate… » without its ellipsis (title of the editor).</summary>
    internal static string TitleOf(string? menuText) => WithoutEllipsis(menuText);

    /// <summary>Accessible name of the rate box (same text as the title).</summary>
    internal static string RateBoxName(string? menuText) => WithoutEllipsis(menuText);

    private static string WithoutEllipsis(string? text) => (text ?? string.Empty).TrimEnd('…', '.', ' ');
}
