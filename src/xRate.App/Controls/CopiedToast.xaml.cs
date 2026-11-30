using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace xRate.App.Controls;

/// <summary>
/// "Copied" confirmation. Display only: bind <see cref="IsOpen"/> and <see cref="Message"/> to
/// CopyFeedbackViewModel.IsVisible / Message, which handles the 2 s duration and the screen reader announcement.
/// Fades in and out unless Windows animations are turned off.
/// </summary>
public sealed partial class CopiedToast : UserControl
{
    /// <summary>Identifies the <see cref="IsOpen"/> dependency property.</summary>
    public static readonly DependencyProperty IsOpenProperty = DependencyProperty.Register(
        nameof(IsOpen), typeof(bool), typeof(CopiedToast),
        new PropertyMetadata(false, (d, _) => ((CopiedToast)d).ApplyIsOpen(animate: true)));

    /// <summary>Identifies the <see cref="Message"/> dependency property.</summary>
    public static readonly DependencyProperty MessageProperty = DependencyProperty.Register(
        nameof(Message), typeof(string), typeof(CopiedToast), new PropertyMetadata(string.Empty));

    public CopiedToast()
    {
        InitializeComponent();
        FadeOutStoryboard.Completed += OnFadeOutCompleted;
        ApplyIsOpen(animate: false);
    }

    /// <summary>True while the confirmation is shown.</summary>
    public bool IsOpen { get => (bool)GetValue(IsOpenProperty); set => SetValue(IsOpenProperty, value); }

    /// <summary>Text shown ("Copied").</summary>
    public string Message { get => (string)GetValue(MessageProperty); set => SetValue(MessageProperty, value); }

    private void ApplyIsOpen(bool animate)
    {
        bool useAnimation = animate && AnimationPreference.IsEnabled;
        if (IsOpen)
        {
            bool wasHidden = ToastRoot.Visibility == Visibility.Collapsed;
            FadeOutStoryboard.Stop();
            ToastRoot.Visibility = Visibility.Visible;
            if (useAnimation)
            {
                if (wasHidden) ToastRoot.Opacity = 0;
                FadeInStoryboard.Begin();
            }
            else
            {
                FadeInStoryboard.Stop();
                ToastRoot.Opacity = 1;
            }
            return;
        }

        bool wasVisible = ToastRoot.Visibility == Visibility.Visible;
        FadeInStoryboard.Stop();
        if (useAnimation && wasVisible)
        {
            ToastRoot.Opacity = 1;
            FadeOutStoryboard.Begin();
        }
        else
        {
            Hide();
        }
    }

    private void OnFadeOutCompleted(object? sender, object e)
    {
        if (!IsOpen) Hide();
    }

    private void Hide()
    {
        FadeOutStoryboard.Stop();
        ToastRoot.Opacity = 0;
        ToastRoot.Visibility = Visibility.Collapsed;
    }
}
