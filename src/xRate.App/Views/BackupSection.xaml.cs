using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using xRate.Presentation.ViewModels;

namespace xRate.App.Views;

/// <summary>
/// "Backup" settings section (phase 7b §2, T22): export / import of the settings (BackupViewModel commands, which open
/// the file pickers), busy ring and status. Hidden while <see cref="BackupViewModel.IsAvailable"/> is false or without
/// ViewModel. The owner (Settings panel) assigns <see cref="ViewModel"/>.
/// </summary>
public sealed partial class BackupSection : UserControl
{
    private BackupViewModel? _viewModel;

    public BackupSection()
    {
        InitializeComponent();
    }

    /// <summary>ViewModel bound with compiled x:Bind.</summary>
    public BackupViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            if (ReferenceEquals(_viewModel, value)) return;
            _viewModel = value;
            Bindings?.Update();
        }
    }

    // ---------- x:Bind functions (one per use) ----------

    internal static Visibility SectionVisibility(bool isAvailable) => isAvailable ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Status line (« Settings exported »…) when there is one and it is not an error.</summary>
    internal static Visibility StatusVisibility(string? text, bool hasError) =>
        !hasError && !string.IsNullOrEmpty(text) ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Same text in the critical color when it is an error.</summary>
    internal static Visibility ErrorVisibility(string? text, bool hasError) =>
        hasError && !string.IsNullOrEmpty(text) ? Visibility.Visible : Visibility.Collapsed;
}
