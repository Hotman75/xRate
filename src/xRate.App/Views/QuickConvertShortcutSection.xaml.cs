using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;

namespace xRate.App.Views;

/// <summary>
/// "Quick convert shortcut" settings section: toggle, one-line description, <see cref="HotkeyRecorder"/> →
/// <see cref="SettingsViewModel.TrySetQuickConvertHotkey"/>, Reset (Ctrl + Alt + K) and status. The owner
/// (Settings panel) assigns <see cref="ViewModel"/> and <see cref="Texts"/>. Recording suspends the quick convert
/// shortcut and is canceled when the section unloads or the ViewModel changes.
/// </summary>
public sealed partial class QuickConvertShortcutSection : UserControl
{
    private SettingsViewModel? _viewModel;
    private IAppTexts _texts = EnglishAppTexts.Instance;

    public QuickConvertShortcutSection()
    {
        InitializeComponent();
        QuickConvertRecorder.RecordingChanged += OnRecordingChanged;
        Unloaded += (_, _) => QuickConvertRecorder.CancelRecording();
    }

    /// <summary>ViewModel bound with compiled x:Bind (quick convert part of <see cref="SettingsViewModel"/>).</summary>
    public SettingsViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            if (ReferenceEquals(_viewModel, value)) return;
            QuickConvertRecorder.CancelRecording(); // resumes the shortcut of the previous ViewModel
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
        args.Accepted = _viewModel.TrySetQuickConvertHotkey(args.Modifiers, args.Key);
    }

    /// <summary>Quick convert shortcut suspended while the recorder listens, then restored.</summary>
    private void OnRecordingChanged(HotkeyRecorder sender, bool recording) => _viewModel?.SetQuickConvertHotkeyRecording(recording);

    private void OnResetClick(object sender, RoutedEventArgs e)
    {
        QuickConvertRecorder.CancelRecording();
        if (_viewModel?.ResetQuickConvertHotkeyCommand.CanExecute(null) == true) _viewModel.ResetQuickConvertHotkeyCommand.Execute(null);
    }

    // ---------- x:Bind functions (one per use) ----------

    internal static string HeaderText(IAppTexts? texts) => texts?.QuickConvertShortcut ?? string.Empty;

    internal static string DescriptionText(IAppTexts? texts) => texts?.QuickConvertShortcutDescription ?? string.Empty;

    internal static string ToggleName(IAppTexts? texts) => texts?.QuickConvertShortcut ?? string.Empty;

    /// <summary>Reset: only when the shortcut is on and not already Ctrl + Alt + K.</summary>
    internal static bool ResetEnabled(bool enabled, bool isDefault) => enabled && !isDefault;

    internal static Visibility StatusVisibility(bool hasProblem) => hasProblem ? Visibility.Collapsed : Visibility.Visible;
}
