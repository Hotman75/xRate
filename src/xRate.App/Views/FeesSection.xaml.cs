using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using xRate.App.Controls;
using xRate.Core.Settings;
using xRate.Presentation.ViewModels;

namespace xRate.App.Views;

/// <summary>
/// "Fees" section: fee in percent, preset list and hint. The owner assigns <see cref="ViewModel"/>
/// (Settings panel, or the editor of the "Fee 2.5%" pill of <see cref="RateContextBar"/>) and disposes it.
/// The preset ComboBox is filled in code (ComboBoxItem.Tag = <see cref="FeePreset"/>) and follows
/// <see cref="FeesViewModel.Preset"/> both ways.
/// The "Check your bank's fee" block follows <see cref="FeesViewModel.BankCheck"/>: its currency ComboBoxes are
/// filled in code with the codes of <see cref="BankMarkupViewModel.Currencies"/> (ComboBoxItem.Content = code).
/// </summary>
public sealed partial class FeesSection : UserControl
{
    private FeesViewModel? _viewModel;
    private BankMarkupViewModel? _bankCheck;
    private bool _syncing;
    private bool _bankSyncing;

    public FeesSection()
    {
        InitializeComponent();
        // Percent in the culture of the numbers, "1,5" and "1.5" accepted.
        FeeBox.NumberFormatter = new CultureNumberFormatter();
        FeeBox.Minimum = FeesViewModel.MinPercent;
        FeeBox.Maximum = FeesViewModel.MaxPercent;
        BankPaidBox.NumberFormatter = new CultureNumberFormatter();
        BankReceivedBox.NumberFormatter = new CultureNumberFormatter();
    }

    /// <summary>ViewModel bound with compiled x:Bind.</summary>
    public FeesViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            if (ReferenceEquals(_viewModel, value)) return;
            if (_viewModel is not null) _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel = value;
            if (_viewModel is not null) _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            Bindings?.Update();
            FillPresets();
            AttachBankCheck(_viewModel?.BankCheck);
        }
    }

    /// <summary>Puts the focus on the fee box (editor of the pill just opened).</summary>
    public void FocusFee() => FeeBox.Focus(Microsoft.UI.Xaml.FocusState.Programmatic);

    /// <summary>Bank check block shown only when the ViewModel provides one (x:Bind function).</summary>
    public static Visibility VisibleIf(BankMarkupViewModel? bankCheck) =>
        bankCheck is null ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>Text shown only when not empty (x:Bind function).</summary>
    public static Visibility VisibleIfText(string? text) =>
        string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(FeesViewModel.Preset)) SelectPreset();
        else if (e.PropertyName == nameof(FeesViewModel.BankCheck)) AttachBankCheck(_viewModel?.BankCheck);
    }

    private void FillPresets()
    {
        _syncing = true;
        try
        {
            PresetBox.Items.Clear();
            if (_viewModel is null) return;
            foreach (FeePreset preset in FeesViewModel.Presets)
            {
                PresetBox.Items.Add(new ComboBoxItem { Content = _viewModel.PresetName(preset), Tag = preset });
            }
        }
        finally
        {
            _syncing = false;
        }
        SelectPreset();
    }

    private void SelectPreset()
    {
        if (_viewModel is null) return;
        _syncing = true;
        try
        {
            foreach (object item in PresetBox.Items)
            {
                if (item is ComboBoxItem { Tag: FeePreset preset } && preset == _viewModel.Preset)
                {
                    PresetBox.SelectedItem = item;
                    return;
                }
            }
            PresetBox.SelectedItem = null;
        }
        finally
        {
            _syncing = false;
        }
    }

    private void OnPresetSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing || _viewModel is null) return;
        if (PresetBox.SelectedItem is ComboBoxItem { Tag: FeePreset preset } && preset != _viewModel.Preset)
        {
            _viewModel.Preset = preset;
        }
    }

    private void AttachBankCheck(BankMarkupViewModel? bankCheck)
    {
        if (ReferenceEquals(_bankCheck, bankCheck)) return;
        if (_bankCheck is not null) _bankCheck.PropertyChanged -= OnBankCheckPropertyChanged;
        _bankCheck = bankCheck;
        if (_bankCheck is not null) _bankCheck.PropertyChanged += OnBankCheckPropertyChanged;
        FillBankCurrencies();
    }

    private void OnBankCheckPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(BankMarkupViewModel.Currencies):
                FillBankCurrencies();
                break;
            case nameof(BankMarkupViewModel.PaidCurrency):
            case nameof(BankMarkupViewModel.ReceivedCurrency):
                SelectBankCurrencies();
                break;
        }
    }

    private void FillBankCurrencies()
    {
        _bankSyncing = true;
        try
        {
            BankPaidCurrencyBox.Items.Clear();
            BankReceivedCurrencyBox.Items.Clear();
            if (_bankCheck is null) return;
            foreach (string code in _bankCheck.Currencies)
            {
                BankPaidCurrencyBox.Items.Add(new ComboBoxItem { Content = code });
                BankReceivedCurrencyBox.Items.Add(new ComboBoxItem { Content = code });
            }
        }
        finally
        {
            _bankSyncing = false;
        }
        SelectBankCurrencies();
    }

    private void SelectBankCurrencies()
    {
        if (_bankCheck is null) return;
        _bankSyncing = true;
        try
        {
            Select(BankPaidCurrencyBox, _bankCheck.PaidCurrency);
            Select(BankReceivedCurrencyBox, _bankCheck.ReceivedCurrency);
        }
        finally
        {
            _bankSyncing = false;
        }

        static void Select(ComboBox box, string code)
        {
            foreach (object item in box.Items)
            {
                if (item is ComboBoxItem { Content: string content } && content == code)
                {
                    box.SelectedItem = item;
                    return;
                }
            }
            box.SelectedItem = null;
        }
    }

    private void OnBankCurrencySelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_bankSyncing || _bankCheck is null || sender is not ComboBox box) return;
        if (box.SelectedItem is not ComboBoxItem { Content: string code }) return;
        if (ReferenceEquals(box, BankPaidCurrencyBox)) _bankCheck.PaidCurrency = code;
        else _bankCheck.ReceivedCurrency = code;
    }
}
