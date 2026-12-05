using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Windows.Widgets.Providers;
using xRate.App.Com;
using xRate.Core.Services;
using xRate.Core.Settings;
using xRate.Core.Widgets;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Launch;

namespace xRate.App.Widgets;

/// <summary>
/// Windows widget provider (definition <see cref="WidgetUpdater.DefinitionId"/>), activated by the Widgets host
/// through COM (<see cref="ComClassIds.WidgetProvider"/>, <c>xRate.App.exe -RegisterProcessAsComServer</c>).
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Content comes from preferences.json and the shared cache; per widget, only its id, size and the
/// <see cref="WidgetViewState"/> of the small card (favorite and direction), kept by the host as <c>CustomState</c>.</item>
/// <item><c>swap</c> / <c>next</c> (small card) → new state stored and the card pushed again.</item>
/// <item>Updates: <see cref="CreateWidget"/>, <see cref="Activate"/> (refreshes the cache when stale), size change,
/// and every <see cref="RefreshInterval"/> while at least one widget is active.</item>
/// <item><c>refresh</c> → <see cref="IRatesService.ForceRefreshAsync"/> then all widgets; <c>open</c> →
/// <c>xrate://pair?base=…&amp;quote=…</c>.</item>
/// <item>The last <see cref="DeleteWidget"/> calls the <c>lastWidgetDeleted</c> callback (the COM server exits).</item>
/// </list>
/// Callbacks may arrive in parallel on MTA threads: the work runs in the background, never throws back to COM.
/// </remarks>
[ComVisible(true)]
[Guid(ComClassIds.WidgetProvider)]
public sealed partial class RateWidgetProvider : IWidgetProvider, IDisposable
{
    /// <summary>Period of the automatic update while a widget is active.</summary>
    public static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(30);

    /// <summary>Time budget of one background update (composition + push).</summary>
    private static readonly TimeSpan WorkTimeout = TimeSpan.FromSeconds(30);

    private readonly IRatesService _rates;
    private readonly IPreferencesService _preferences;
    private readonly WidgetUpdater _updater;
    private readonly IAppLauncher _launcher;
    private readonly Action _lastWidgetDeleted;

    private readonly ConcurrentDictionary<string, WidgetSize> _widgets = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, byte> _active = new(StringComparer.Ordinal);
    private readonly CancellationTokenSource _lifetime = new();
    private readonly Lock _timerLock = new();
    private Timer? _timer;
    private int _disposed;

    /// <param name="rates">Shared rates cache (refresh action).</param>
    /// <param name="preferences">Preferences (current source, for actions without a base).</param>
    /// <param name="updater">Pushes the cards.</param>
    /// <param name="launcher">Opens xRate (open action).</param>
    /// <param name="lastWidgetDeleted">Called when the last pinned widget is deleted.</param>
    public RateWidgetProvider(
        IRatesService rates,
        IPreferencesService preferences,
        WidgetUpdater updater,
        IAppLauncher launcher,
        Action lastWidgetDeleted)
    {
        _rates = rates ?? throw new ArgumentNullException(nameof(rates));
        _preferences = preferences ?? throw new ArgumentNullException(nameof(preferences));
        _updater = updater ?? throw new ArgumentNullException(nameof(updater));
        _launcher = launcher ?? throw new ArgumentNullException(nameof(launcher));
        _lastWidgetDeleted = lastWidgetDeleted ?? throw new ArgumentNullException(nameof(lastWidgetDeleted));

        // Widgets already pinned (provider restarted by the host); empty without a Widgets board.
        foreach (var (id, size) in WidgetUpdater.ReadPinnedWidgets())
        {
            _widgets[id] = size;
        }
    }

    public void CreateWidget(WidgetContext widgetContext)
    {
        if (widgetContext is null) return;
        var size = WidgetSizeMapper.ToCard(widgetContext.Size);
        _widgets[widgetContext.Id] = size;
        string id = widgetContext.Id;
        RunInBackground(ct => _updater.UpdateAsync(id, size, refreshIfStale: true, ct));
    }

    public void DeleteWidget(string widgetId, string customState)
    {
        bool removed = false;
        if (widgetId is not null)
        {
            removed = _widgets.TryRemove(widgetId, out _);
            _active.TryRemove(widgetId, out _);
        }
        UpdateTimer();

        // Only the deletion of the last known widget ends the provider (not a repeated or unknown id).
        if (removed && _widgets.IsEmpty) _lastWidgetDeleted();
    }

    public void OnActionInvoked(WidgetActionInvokedArgs actionInvokedArgs)
    {
        if (actionInvokedArgs is null) return;

        string source = _preferences.Current.SourceCurrency;
        var action = WidgetActionParser.Parse(actionInvokedArgs.Verb, actionInvokedArgs.Data, source);
        switch (action.Kind)
        {
            case WidgetActionKind.Refresh:
                RunInBackground(async ct =>
                {
                    await _rates.ForceRefreshAsync(ct).ConfigureAwait(false);
                    await _updater.UpdateAllAsync(refreshIfStale: false, ct).ConfigureAwait(false);
                });
                break;

            case WidgetActionKind.Open:
                var request = new ActivationRequest(action.Base, action.Quote);
                RunInBackground(_ => _launcher.OpenAsync(request));
                break;

            case WidgetActionKind.Swap:
            case WidgetActionKind.Next:
                ChangeState(actionInvokedArgs, action);
                break;
        }
    }

    /// <summary>
    /// "Swap" / "Next" of the small card: the state carried by the button (the card knows the favorites count), or
    /// the action applied to the state kept by the host; stored with the new card (<c>CustomState</c>).
    /// </summary>
    private void ChangeState(WidgetActionInvokedArgs args, WidgetAction action)
    {
        var context = args.WidgetContext;
        if (context is null || string.IsNullOrEmpty(context.Id)) return;

        string id = context.Id;
        var size = WidgetSizeMapper.ToCard(context.Size);
        _widgets[id] = size;
        string? customState = args.CustomState;
        RunInBackground(ct =>
        {
            var target = action.TargetState ?? Apply(action.Kind, CurrentState(id, customState));
            return _updater.UpdateAsync(id, size, target, refreshIfStale: false, ct);
        });
    }

    /// <summary>State of the action's arguments, otherwise the one kept by the host.</summary>
    private static WidgetViewState CurrentState(string widgetId, string? customState) =>
        WidgetViewState.TryParse(customState, out var state) ? state : WidgetUpdater.ReadState(widgetId);

    /// <summary>Swap: other direction; next: index + 1 (wrapped by the favorites count when the card is composed).</summary>
    private static WidgetViewState Apply(WidgetActionKind kind, WidgetViewState state) =>
        kind == WidgetActionKind.Swap ? state.Swapped() : state.Next(favoriteCount: 0);

    public void OnWidgetContextChanged(WidgetContextChangedArgs contextChangedArgs)
    {
        var context = contextChangedArgs?.WidgetContext;
        if (context is null) return;

        var size = WidgetSizeMapper.ToCard(context.Size);
        _widgets[context.Id] = size;
        string id = context.Id;
        RunInBackground(ct => _updater.UpdateAsync(id, size, refreshIfStale: false, ct));
    }

    public void Activate(WidgetContext widgetContext)
    {
        if (widgetContext is null) return;

        var size = WidgetSizeMapper.ToCard(widgetContext.Size);
        _widgets[widgetContext.Id] = size;
        _active[widgetContext.Id] = 0;
        UpdateTimer();

        string id = widgetContext.Id;
        RunInBackground(ct => _updater.UpdateAsync(id, size, refreshIfStale: true, ct));
    }

    public void Deactivate(string widgetId)
    {
        if (widgetId is not null) _active.TryRemove(widgetId, out _);
        UpdateTimer();
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;

        lock (_timerLock)
        {
            _timer?.Dispose();
            _timer = null;
        }
        _lifetime.Cancel();
        _lifetime.Dispose();
    }

    /// <summary>Starts the periodic update while a widget is active, stops it otherwise.</summary>
    private void UpdateTimer()
    {
        lock (_timerLock)
        {
            if (Volatile.Read(ref _disposed) != 0) return;

            if (_active.IsEmpty)
            {
                _timer?.Dispose();
                _timer = null;
            }
            else
            {
                _timer ??= new Timer(OnTimerTick, null, RefreshInterval, RefreshInterval);
            }
        }
    }

    private void OnTimerTick(object? state) =>
        RunInBackground(ct => _updater.UpdateAllAsync(refreshIfStale: true, ct));

    /// <summary>Runs <paramref name="work"/> off the COM thread, bounded in time; failures are swallowed.</summary>
    private void RunInBackground(Func<CancellationToken, Task> work)
    {
        CancellationToken lifetime;
        try
        {
            lifetime = _lifetime.Token;
        }
        catch (ObjectDisposedException)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
                timeout.CancelAfter(WorkTimeout);
                await work(timeout.Token).ConfigureAwait(false);
            }
            catch
            {
                // Never throws back to the Widgets host.
            }
        });
    }
}
