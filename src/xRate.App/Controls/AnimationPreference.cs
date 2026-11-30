using Windows.UI.ViewManagement;

namespace xRate.App.Controls;

/// <summary>Windows "Animation effects" setting (Settings › Accessibility › Visual effects), read live.</summary>
internal static class AnimationPreference
{
    private static readonly UISettings s_settings = new();

    /// <summary>False when the user turned animations off: controls then jump to their final state.</summary>
    public static bool IsEnabled => s_settings.AnimationsEnabled;
}
