using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using xRate.Presentation.ViewModels;

namespace xRate.App.Views;

/// <summary>
/// Rate alert editor (T17), bound to <see cref="AlertEditorViewModel"/> with compiled x:Bind. Enter saves
/// (when <see cref="AlertEditorViewModel.CanSave"/>), Escape cancels; the threshold box takes the focus when the
/// view loads and whenever a ViewModel is assigned (<see cref="FocusThreshold"/>). The owner (section or presenter)
/// closes the view on <see cref="AlertEditorViewModel.Closed"/>.
/// </summary>
public sealed partial class AlertEditorView : UserControl
{
    private AlertEditorViewModel? _viewModel;

    public AlertEditorView()
    {
        InitializeComponent();
        Loaded += (_, _) => FocusThreshold();
    }

    /// <summary>Editor bound with compiled x:Bind.</summary>
    public AlertEditorViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            if (ReferenceEquals(_viewModel, value)) return;
            _viewModel = value;
            Bindings?.Update();
            if (IsLoaded && value is not null) FocusThreshold();
        }
    }

    /// <summary>Puts the focus on the threshold box and selects its content.</summary>
    public void FocusThreshold()
    {
        if (ThresholdBox.Focus(FocusState.Programmatic)) ThresholdBox.SelectAll();
    }

    private void OnRootKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (_viewModel is null) return;
        if (e.Key == VirtualKey.Escape)
        {
            if (_viewModel.CancelCommand.CanExecute(null)) _viewModel.CancelCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.Enter && e.OriginalSource is not Button)
        {
            // Buttons keep their own Enter (Cancel, Delete must not save).
            if (_viewModel.SaveCommand.CanExecute(null)) _viewModel.SaveCommand.Execute(null);
            e.Handled = true;
        }
    }
}
