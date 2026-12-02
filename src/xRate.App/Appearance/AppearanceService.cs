using System;
using System.Collections.Generic;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using xRate.Core.Settings;

namespace xRate.App.Appearance;

/// <summary>
/// Thème clair/sombre partagé par toutes les fenêtres enregistrées et bascule
/// accent de marque (Themes/BrandAccent.xaml) / accent Windows.
/// Doit être utilisé sur le thread UI. Base : prototypes/VisualProto/AppearanceManager.cs.
/// </summary>
public sealed class AppearanceService
{
    /// <summary>Source du dictionnaire d'accent de marque, à fusionner en dernier dans App.xaml.</summary>
    public static readonly Uri BrandAccentSource = new("ms-appx:///Themes/BrandAccent.xaml");

    private readonly List<Window> _windows = [];
    private ResourceDictionary? _brandDictionary;

    /// <summary>Thème demandé (System = suit Windows).</summary>
    public AppTheme Theme { get; private set; } = AppTheme.System;

    /// <summary>True si l'accent Windows remplace le bleu de marque.</summary>
    public bool UseWindowsAccent { get; private set; }

    /// <summary>Levé après chaque <see cref="Apply"/> qui change quelque chose.</summary>
    public event EventHandler? Changed;

    /// <summary>
    /// Enregistre une fenêtre : lui applique le thème courant (contenu + boutons de légende)
    /// et la retire automatiquement à sa fermeture. À appeler une fois <see cref="Window.Content"/> défini.
    /// </summary>
    public void Register(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (_windows.Contains(window)) return;

        _windows.Add(window);
        window.Closed += OnWindowClosed;
        ApplyTo(window);
    }

    /// <summary>Retire une fenêtre enregistrée (son hôte est libéré avant sa fermeture) ; sans effet si elle ne l'est pas.</summary>
    public void Unregister(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (!_windows.Remove(window)) return;
        window.Closed -= OnWindowClosed;
    }

    /// <summary>Applique le thème et le choix d'accent à toutes les fenêtres enregistrées.</summary>
    public void Apply(AppTheme theme, bool useWindowsAccent)
    {
        bool themeChanged = theme != Theme;
        bool accentChanged = useWindowsAccent != UseWindowsAccent || _brandDictionary is null;

        Theme = theme;
        if (accentChanged) SetBrandAccent(!useWindowsAccent);
        UseWindowsAccent = useWindowsAccent;

        foreach (var window in _windows.ToArray())
        {
            if (accentChanged) ForceThemeResourceRefresh(window);
            ApplyTo(window);
        }

        if (themeChanged || accentChanged) Changed?.Invoke(this, EventArgs.Empty);
    }

    private void OnWindowClosed(object sender, WindowEventArgs args)
    {
        if (sender is Window window)
        {
            window.Closed -= OnWindowClosed;
            _windows.Remove(window);
        }
    }

    /// <summary>Ajoute (marque) ou retire (accent Windows) le dictionnaire BrandAccent.xaml.</summary>
    private void SetBrandAccent(bool useBrand)
    {
        var merged = Application.Current.Resources.MergedDictionaries;
        _brandDictionary ??= FindBrandDictionary(merged) ?? new ResourceDictionary { Source = BrandAccentSource };

        bool present = merged.Contains(_brandDictionary);
        if (useBrand && !present) merged.Add(_brandDictionary);
        else if (!useBrand && present) merged.Remove(_brandDictionary);
    }

    private static ResourceDictionary? FindBrandDictionary(IList<ResourceDictionary> merged)
    {
        for (int i = merged.Count - 1; i >= 0; i--)
        {
            var source = merged[i].Source;
            if (source is not null && source.AbsolutePath.EndsWith("/Themes/BrandAccent.xaml", StringComparison.OrdinalIgnoreCase))
                return merged[i];
        }
        return null;
    }

    private static ElementTheme ToElementTheme(AppTheme theme) => theme switch
    {
        AppTheme.Light => ElementTheme.Light,
        AppTheme.Dark => ElementTheme.Dark,
        _ => ElementTheme.Default,
    };

    private static TitleBarTheme ToTitleBarTheme(AppTheme theme) => theme switch
    {
        AppTheme.Light => TitleBarTheme.Light,
        AppTheme.Dark => TitleBarTheme.Dark,
        _ => TitleBarTheme.UseDefaultAppMode,
    };

    private void ApplyTo(Window window)
    {
        if (window.Content is FrameworkElement root)
            root.RequestedTheme = ToElementTheme(Theme);

        // Les boutons de légende suivent le même thème que le contenu.
        window.AppWindow.TitleBar.PreferredTheme = ToTitleBarTheme(Theme);
    }

    /// <summary>
    /// Les ThemeResource ne sont réévalués qu'au changement de thème : un aller-retour
    /// force la prise en compte de la nouvelle rampe SystemAccentColor*.
    /// </summary>
    private void ForceThemeResourceRefresh(Window window)
    {
        if (window.Content is not FrameworkElement root) return;
        var actual = root.ActualTheme;
        root.RequestedTheme = actual == ElementTheme.Dark ? ElementTheme.Light : ElementTheme.Dark;
        root.RequestedTheme = Theme == AppTheme.System ? actual : ToElementTheme(Theme);
    }
}
