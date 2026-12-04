using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;

namespace xRate.App.Views;

/// <summary>
/// "Convert clipboard shortcut" settings section (phase 7b §2, T22): toggle, <see cref="HotkeyRecorder"/> →
/// <see cref="SettingsViewModel.TrySetClipboardHotkey"/>, Reset (Ctrl + Alt + C), status, and the two options
/// "Copy the result to the clipboard" / "Convert the selected text". The owner (Settings panel) assigns
/// <see cref="ViewModel"/> and <see cref="Texts"/>. Recording suspends the clipboard shortcut and is canceled when the
/// section unloads or the ViewModel changes.
/// </summary>
public sealed partial class ClipboardShortcutSection : UserControl
{
    private SettingsViewModel? _viewModel;
    private IAppTexts _texts = EnglishAppTexts.Instance;

    public ClipboardShortcutSection()
    {
        InitializeComponent();
        ClipboardRecorder.RecordingChanged += OnRecordingChanged;
        Unloaded += (_, _) => ClipboardRecorder.CancelRecording();
    }

    /// <summary>ViewModel bound with compiled x:Bind (clipboard part of <see cref="SettingsViewModel"/>).</summary>
    public SettingsViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            if (ReferenceEquals(_viewModel, value)) return;
            ClipboardRecorder.CancelRecording(); // resumes the shortcut of the previous ViewModel
            _viewModel = value;
            Bindings?.Update();
        }
    }

    /// <summary>Interface texts; English by default and when set to null.</summary>
    public IAppTexts Texts
    {
        get => _texts;
        set
        {
            var texts = value ?? EnglishAppTexts.Instance;
            if (ReferenceEquals(_texts, texts)) return;
            _texts = texts;
            Bindings?.Update();
        }
    }

    /// <summary>Shortcut captured: accepted when the ViewModel takes it (valid, not refused by Windows).</summary>
    private void OnHotkeyRecorded(HotkeyRecorder sender, HotkeyRecordedEventArgs args)
    {
        if (_viewModel is null) return;
        args.Accepted = _viewModel.TrySetClipboardHotkey(args.Modifiers, args.Key);
    }

    /// <summary>Clipboard shortcut suspended while the recorder listens, then restored.</summary>
    private void OnRecordingChanged(HotkeyRecorder sender, bool recording) => _viewModel?.SetClipboardHotkeyRecording(recording);

    private void OnResetClick(object sender, RoutedEventArgs e)
    {
        ClipboardRecorder.CancelRecording();
        if (_viewModel?.ResetClipboardHotkeyCommand.CanExecute(null) == true) _viewModel.ResetClipboardHotkeyCommand.Execute(null);
    }

    private void OnCopyResultClick(object sender, RoutedEventArgs e)
    {
        if (_viewModel is not null) _viewModel.ClipboardCopyResult = CopyResultBox.IsChecked == true;
    }

    private void OnUseSelectionClick(object sender, RoutedEventArgs e)
    {
        if (_viewModel is not null) _viewModel.ClipboardUseSelection = UseSelectionBox.IsChecked == true;
    }

    // ---------- x:Bind functions (one per use) ----------

    internal static string HeaderText(IAppTexts? texts) => texts?.ClipboardShortcut ?? string.Empty;

    internal static string ToggleName(IAppTexts? texts) => texts?.ClipboardShortcut ?? string.Empty;

    internal static string CopyResultText(IAppTexts? texts) => texts?.ClipboardCopyResult ?? string.Empty;

    internal static string UseSelectionText(IAppTexts? texts) => texts?.ClipboardUseSelection ?? string.Empty;

    /// <summary>Reset: only when the shortcut is on and not already Ctrl + Alt + C.</summary>
    internal static bool ResetEnabled(bool enabled, bool isDefault) => enabled && !isDefault;

    internal static Visibility StatusVisibility(bool hasProblem) => hasProblem ? Visibility.Collapsed : Visibility.Visible;

    internal static bool? Checked(bool value) => value;

    internal static bool? CheckedSelection(bool value) => value;
}
