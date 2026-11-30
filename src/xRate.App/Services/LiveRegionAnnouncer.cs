using System;
using Microsoft.UI.Xaml.Controls;
using xRate.App.Helpers;
using xRate.Presentation.Abstractions;

namespace xRate.App.Services;

/// <summary>
/// <see cref="IAnnouncer"/> par région live : le message est écrit dans un TextBlock
/// (AutomationProperties.LiveSetting défini dans le XAML, idéalement invisible à l'écran) puis
/// <see cref="AccessibilityHelper.AnnounceLiveRegion"/> notifie le Narrateur.
/// La cible est attachée par la fenêtre (T9) ; sans cible, les annonces sont ignorées. Thread UI uniquement.
/// </summary>
public sealed class LiveRegionAnnouncer : IAnnouncer
{
    private TextBlock? _target;

    /// <summary>Région live utilisée pour les annonces (null pour détacher).</summary>
    public void Attach(TextBlock? target) => _target = target;

    public void Announce(string message)
    {
        if (string.IsNullOrWhiteSpace(message) || _target is null) return;

        // Même texte deux fois de suite : on vide d'abord pour que l'annonce soit répétée.
        if (string.Equals(_target.Text, message, StringComparison.Ordinal))
            _target.Text = string.Empty;

        _target.Text = message;
        AccessibilityHelper.AnnounceLiveRegion(_target);
    }
}
