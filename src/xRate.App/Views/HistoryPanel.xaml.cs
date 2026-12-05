using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using xRate.Presentation.ViewModels;

namespace xRate.App.Views;

/// <summary>
/// Conversion history, content of a 300 px Flyout opened by the footer "History" button.
/// A click on an item reloads it on the board (<see cref="ConversionHistoryViewModel.ReloadCommand"/>), then
/// <see cref="CloseRequested"/> is raised (relayed from <see cref="ConversionHistoryViewModel.ReloadDone"/>): the owner
/// hides the Flyout. "…" and right click / Shift+F10 open Copy result / Remove (menu built in code).
/// </summary>
public sealed partial class HistoryPanel : UserControl
{
    private ConversionHistoryViewModel? _viewModel;

    public HistoryPanel()
    {
        InitializeComponent();
    }

    /// <summary>Raised after an item was reloaded on the board (close the Flyout).</summary>
    public event EventHandler? CloseRequested;

    /// <summary>ViewModel bound with compiled x:Bind.</summary>
    public ConversionHistoryViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            if (ReferenceEquals(_viewModel, value)) return;
            if (_viewModel is not null) _viewModel.ReloadDone -= OnReloadDone;
            _viewModel = value;
            if (_viewModel is not null) _viewModel.ReloadDone += OnReloadDone;
            Bindings?.Update();
        }
    }

    private void OnReloadDone(object? sender, EventArgs e) => CloseRequested?.Invoke(this, EventArgs.Empty);

    private static ConversionHistoryItemViewModel? ItemOf(object sender) =>
        (sender as FrameworkElement)?.DataContext as ConversionHistoryItemViewModel;

    private void OnItemClick(object sender, RoutedEventArgs e)
    {
        if (_viewModel is null || ItemOf(sender) is not { } item) return;
        if (_viewModel.ReloadCommand.CanExecute(item)) _viewModel.ReloadCommand.Execute(item);
    }

    private void OnItemMoreClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement anchor && ItemOf(sender) is { } item)
        {
            BuildMenu(item)?.ShowAt(anchor, new FlyoutShowOptions { Placement = FlyoutPlacementMode.BottomEdgeAlignedRight });
        }
    }

    private void OnItemContextRequested(UIElement sender, ContextRequestedEventArgs args)
    {
        if (ItemOf(sender) is not { } item || BuildMenu(item) is not { } menu) return;
        args.Handled = true;
        var options = new FlyoutShowOptions();
        if (args.TryGetPosition(sender, out var point)) options.Position = point;
        menu.ShowAt(sender, options);
    }

    /// <summary>"Copy result", "Copy receipt" and "Remove" for <paramref name="item"/>.</summary>
    private MenuFlyout? BuildMenu(ConversionHistoryItemViewModel item)
    {
        if (_viewModel is not { } vm) return null;
        var copy = new MenuFlyoutItem
        {
            Text = vm.CopyResultText,
            Icon = new FontIcon { Glyph = "" },
            Command = vm.CopyResultCommand,
            CommandParameter = item,
        };
        var receipt = new MenuFlyoutItem
        {
            Text = vm.CopyReceiptText,
            Command = vm.CopyReceiptCommand,
            CommandParameter = item,
        };
        var remove = new MenuFlyoutItem
        {
            Text = vm.RemoveText,
            Icon = new FontIcon { Glyph = "" },
            Command = vm.RemoveCommand,
            CommandParameter = item,
        };
        var menu = new MenuFlyout();
        menu.Items.Add(copy);
        menu.Items.Add(receipt);
        menu.Items.Add(remove);
        return menu;
    }

    // ---------- x:Bind functions (one per use) ----------

    internal static Visibility EmptyVisibility(bool isEmpty) => isEmpty ? Visibility.Visible : Visibility.Collapsed;

    internal static Visibility ListVisibility(bool isEmpty) => isEmpty ? Visibility.Collapsed : Visibility.Visible;

    internal static Visibility ClearVisibility(bool isEmpty) => isEmpty ? Visibility.Collapsed : Visibility.Visible;

    internal static bool ToastOpen(bool isVisible) => isVisible;

    internal static string ToastMessage(string? message) => message ?? string.Empty;
}
