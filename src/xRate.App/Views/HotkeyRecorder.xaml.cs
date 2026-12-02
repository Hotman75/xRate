using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;
using Windows.System;
using Windows.UI.Core;
using xRate.Core.Settings;

namespace xRate.App.Views;

/// <summary>
/// Global shortcut recorder (T14): shows <see cref="Text"/> ("Ctrl + Alt + X"); a click starts listening
/// ("Press a shortcut…"), Escape or losing the focus cancels; the first non-modifier key pressed with at least one
/// modifier raises <see cref="HotkeyRecorded"/> (modifiers read with InputKeyboardSource.GetKeyStateForCurrentThread).
/// <see cref="HasError"/> shows the error state (conflict or failed registration).
/// <see cref="RecordingChanged"/> lets the owner suspend the global shortcut while listening, so it reaches the recorder.
/// </summary>
public sealed partial class HotkeyRecorder : UserControl
{
    /// <summary>Identifies the <see cref="Text"/> dependency property.</summary>
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(HotkeyRecorder), new PropertyMetadata(string.Empty));

    /// <summary>Identifies the <see cref="HasError"/> dependency property.</summary>
    public static readonly DependencyProperty HasErrorProperty = DependencyProperty.Register(
        nameof(HasError), typeof(bool), typeof(HotkeyRecorder),
        new PropertyMetadata(false, (d, _) => ((HotkeyRecorder)d).UpdateErrorState()));

    /// <summary>Identifies the <see cref="AccessibleName"/> dependency property.</summary>
    public static readonly DependencyProperty AccessibleNameProperty = DependencyProperty.Register(
        nameof(AccessibleName), typeof(string), typeof(HotkeyRecorder), new PropertyMetadata(string.Empty));

    private bool _isRecording;

    public HotkeyRecorder()
    {
        InitializeComponent();
        IsEnabledChanged += (_, _) => { if (!IsEnabled) StopRecording(); };
        Loaded += (_, _) => UpdateErrorState();
        Unloaded += (_, _) => StopRecording();
    }

    /// <summary>
    /// Shortcut captured while listening. Set <see cref="HotkeyRecordedEventArgs.Accepted"/> to end the recording;
    /// left false, the recorder keeps listening.
    /// </summary>
    public event TypedEventHandler<HotkeyRecorder, HotkeyRecordedEventArgs>? HotkeyRecorded;

    /// <summary>Listening started (true) or ended (false): the global shortcut is suspended meanwhile by the owner.</summary>
    public event TypedEventHandler<HotkeyRecorder, bool>? RecordingChanged;

    /// <summary>Shortcut shown when not listening.</summary>
    public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }

    /// <summary>Name announced by screen readers (set by the owner, localized through x:Uid).</summary>
    public string AccessibleName { get => (string)GetValue(AccessibleNameProperty); set => SetValue(AccessibleNameProperty, value); }

    /// <summary>Error state (red outline and icon).</summary>
    public bool HasError { get => (bool)GetValue(HasErrorProperty); set => SetValue(HasErrorProperty, value); }

    /// <summary>True while waiting for a shortcut.</summary>
    public bool IsRecording => _isRecording;

    /// <summary>Stops listening without change.</summary>
    public void CancelRecording() => StopRecording();

    private void OnRecordClick(object sender, RoutedEventArgs e)
    {
        if (_isRecording) StopRecording();
        else StartRecording();
    }

    private void OnRecordLostFocus(object sender, RoutedEventArgs e) => StopRecording();

    private void OnRecordPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (!_isRecording) return;
        var key = e.Key;

        if (key == VirtualKey.Escape)
        {
            StopRecording();
            e.Handled = true;
            return;
        }

        var modifiers = ReadModifiers();
        // Tab alone keeps its navigation role (the focus leaves, which cancels).
        if (key == VirtualKey.Tab && modifiers == HotkeyModifiers.None) return;

        // Every other key is swallowed while listening (Space/Enter must not re-click the button).
        e.Handled = true;
        if (IsModifierKey(key) || modifiers == HotkeyModifiers.None) return;

        var args = new HotkeyRecordedEventArgs(modifiers, (int)key);
        HotkeyRecorded?.Invoke(this, args);
        if (args.Accepted) StopRecording();
    }

    private void StartRecording()
    {
        _isRecording = true;
        VisualStateManager.GoToState(this, "Recording", useTransitions: false);
        RecordingChanged?.Invoke(this, true);
        RecordButton.Focus(FocusState.Programmatic);
        Announce(PromptText.Text);
    }

    private void StopRecording()
    {
        if (!_isRecording) return;
        _isRecording = false;
        VisualStateManager.GoToState(this, "Idle", useTransitions: false);
        RecordingChanged?.Invoke(this, false);
    }

    private void UpdateErrorState() =>
        VisualStateManager.GoToState(this, HasError ? "Error" : "NoError", useTransitions: false);

    /// <summary>Screen reader: "Press a shortcut…" when listening starts (the visible text changes inside the button).</summary>
    private void Announce(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        var peer = FrameworkElementAutomationPeer.FromElement(RecordButton) ?? FrameworkElementAutomationPeer.CreatePeerForElement(RecordButton);
        peer?.RaiseNotificationEvent(
            AutomationNotificationKind.ActionCompleted,
            AutomationNotificationProcessing.ImportantMostRecent,
            text,
            "HotkeyRecorderListening");
    }

    private static HotkeyModifiers ReadModifiers()
    {
        var modifiers = HotkeyModifiers.None;
        if (IsDown(VirtualKey.Control)) modifiers |= HotkeyModifiers.Control;
        if (IsDown(VirtualKey.Menu)) modifiers |= HotkeyModifiers.Alt;
        if (IsDown(VirtualKey.Shift)) modifiers |= HotkeyModifiers.Shift;
        if (IsDown(VirtualKey.LeftWindows) || IsDown(VirtualKey.RightWindows)) modifiers |= HotkeyModifiers.Win;
        return modifiers;
    }

    private static bool IsDown(VirtualKey key) =>
        (InputKeyboardSource.GetKeyStateForCurrentThread(key) & CoreVirtualKeyStates.Down) == CoreVirtualKeyStates.Down;

    private static bool IsModifierKey(VirtualKey key) => key is
        VirtualKey.Control or VirtualKey.LeftControl or VirtualKey.RightControl
        or VirtualKey.Menu or VirtualKey.LeftMenu or VirtualKey.RightMenu
        or VirtualKey.Shift or VirtualKey.LeftShift or VirtualKey.RightShift
        or VirtualKey.LeftWindows or VirtualKey.RightWindows;
}
