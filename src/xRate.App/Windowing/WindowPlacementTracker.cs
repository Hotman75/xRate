using System;
using System.Threading.Tasks;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using xRate.Core.Settings;
using xRate.Presentation.Windowing;

namespace xRate.App.Windowing;

/// <summary>
/// Suit la position et la taille d'une fenêtre et les enregistre via <c>save</c> :
/// sauvegarde regroupée (~500 ms après le dernier déplacement/redimensionnement) et à la fermeture.
/// Rien n'est enregistré tant que la fenêtre est maximisée ou réduite (l'état maximisé n'est pas mémorisé) :
/// le dernier placement « normal » connu est conservé. Thread UI uniquement.
/// </summary>
public sealed class WindowPlacementTracker : IDisposable
{
    /// <summary>Délai de regroupement par défaut.</summary>
    public static readonly TimeSpan DefaultDebounce = TimeSpan.FromMilliseconds(500);

    private readonly Window _window;
    private readonly AppWindow _appWindow;
    private readonly Func<WindowPlacement, Task> _save;
    private readonly DispatcherQueueTimer _timer;

    private ScreenRect? _pending;   // dernier placement normal observé, pas encore enregistré
    private ScreenRect? _lastSaved; // dernier placement transmis à _save
    private bool _disposed;

    /// <param name="window">Fenêtre suivie (thread UI).</param>
    /// <param name="save">Écriture du placement (ex. PreferencesUpdater, câblé en T9). Les erreurs sont avalées.</param>
    /// <param name="debounce">Délai de regroupement ; <see cref="DefaultDebounce"/> si null.</param>
    public WindowPlacementTracker(Window window, Func<WindowPlacement, Task> save, TimeSpan? debounce = null)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
        _save = save ?? throw new ArgumentNullException(nameof(save));
        _appWindow = window.AppWindow;

        _timer = window.DispatcherQueue.CreateTimer();
        _timer.Interval = debounce ?? DefaultDebounce;
        _timer.IsRepeating = false;
        _timer.Tick += OnTimerTick;

        _appWindow.Changed += OnAppWindowChanged;
        _window.Closed += OnWindowClosed;
    }

    /// <summary>Dernière sauvegarde lancée (à attendre avant de quitter si besoin) ; tâche terminée sinon.</summary>
    public Task PendingSave { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Indique le placement déjà connu du stockage (ex. celui restauré au démarrage)
    /// pour éviter une écriture inutile s'il n'a pas changé.
    /// </summary>
    public void SetKnownPlacement(WindowPlacement? placement) =>
        _lastSaved = placement is null ? null : ScreenRect.FromPlacement(placement);

    /// <summary>Enregistre immédiatement le placement en attente, s'il y en a un.</summary>
    public Task FlushAsync()
    {
        _timer.Stop();
        if (_pending is not { } rect || rect == _lastSaved) return PendingSave;

        _pending = null;
        _lastSaved = rect;
        PendingSave = SaveSafeAsync(rect.ToPlacement());
        return PendingSave;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer.Stop();
        _timer.Tick -= OnTimerTick;
        _appWindow.Changed -= OnAppWindowChanged;
        _window.Closed -= OnWindowClosed;
    }

    private void OnAppWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (!args.DidPositionChange && !args.DidSizeChange && !args.DidPresenterChange) return;
        if (!IsRestored(sender)) return; // maximisée ou réduite : on garde le dernier placement normal

        var pos = sender.Position;
        var size = sender.Size;
        var rect = new ScreenRect(pos.X, pos.Y, size.Width, size.Height);
        if (rect.IsEmpty) return;

        _pending = rect;
        _timer.Stop();
        _timer.Start();
    }

    private void OnTimerTick(DispatcherQueueTimer sender, object args) => _ = FlushAsync();

    private void OnWindowClosed(object sender, WindowEventArgs args)
    {
        _ = FlushAsync();
        Dispose();
    }

    // Plein écran / superposition compacte : pas de placement « normal » à mémoriser.
    private static bool IsRestored(AppWindow appWindow) =>
        appWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Restored };

    private async Task SaveSafeAsync(WindowPlacement placement)
    {
        try
        {
            await _save(placement).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Placement non enregistré : sans gravité, la fenêtre reprendra sa taille par défaut.
        }
    }
}
