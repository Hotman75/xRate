using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Windows.Widgets.Providers;
using xRate.Core.Widgets;
using xRate.Presentation.Abstractions;

namespace xRate.App.Widgets;

/// <summary>
/// Pushes the xRate card to the widgets pinned in the Windows Widgets board (<see cref="WidgetManager"/>):
/// template of <see cref="WidgetTemplates"/> + data JSON of <see cref="IWidgetCardComposer"/>.
/// Used by the widget provider, the background task and the app (after a sync). The list, sizes and per-widget
/// states (<see cref="WidgetViewState"/>, kept by the host as <c>CustomState</c>) are read from
/// <see cref="WidgetManager.GetWidgetInfos"/> on every refresh; only the provider writes a state (swap / next).
/// Everything is under <c>try</c>: without a Widgets board (Windows 10, Web Experience Pack missing) it is a no-op.
/// </summary>
public sealed class WidgetUpdater : IWidgetRefresher, IDisposable
{
    /// <summary>Id of the widget definition in Package.appxmanifest.</summary>
    public const string DefinitionId = "xRate_Rates";

    private readonly IWidgetCardComposer _composer;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _disposed;

    public WidgetUpdater(IWidgetCardComposer composer)
    {
        _composer = composer ?? throw new ArgumentNullException(nameof(composer));
    }

    public Task RefreshAllAsync(CancellationToken ct) => UpdateAllAsync(refreshIfStale: false, ct);

    /// <summary>
    /// Updates every pinned xRate widget; <paramref name="refreshIfStale"/> refreshes the shared rates cache first
    /// when it is stale (widget provider timer and activation). Never throws.
    /// </summary>
    public async Task UpdateAllAsync(bool refreshIfStale, CancellationToken ct)
    {
        if (ReadPinnedWidgetStates().Count == 0) return;

        if (!await EnterAsync(ct).ConfigureAwait(false)) return;
        try
        {
            // Read under the gate: a state just written by the provider is seen here.
            var targets = ReadPinnedWidgetStates();

            // One composition per size and state (all widgets of a size in the same state show the same card).
            var dataByCard = new Dictionary<(WidgetSize Size, WidgetViewState State), string>();
            foreach (var (id, size, state) in targets)
            {
                var card = (Size: size, State: CardStateOf(size, state));
                if (!dataByCard.TryGetValue(card, out var data))
                {
                    data = await _composer.ComposeJsonAsync(card.Size, card.State, refreshIfStale, ct).ConfigureAwait(false);
                    dataByCard[card] = data;
                    refreshIfStale = false; // the cache is fresh after the first composition
                }
                // State left as the host keeps it (null): only the provider writes it.
                Push(id, size, data, customState: null);
            }
        }
        catch
        {
            // Never throws (contract).
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Updates the widget <paramref name="widgetId"/> of <paramref name="size"/> in the state kept by the host
    /// (<see cref="WidgetViewState.Default"/> when none). Never throws.
    /// </summary>
    public Task UpdateAsync(string widgetId, WidgetSize size, bool refreshIfStale, CancellationToken ct) =>
        UpdateCoreAsync(widgetId, size, stateOf: null, refreshIfStale, ct);

    /// <summary>
    /// Updates the widget <paramref name="widgetId"/> of <paramref name="size"/> in <paramref name="state"/> and
    /// stores that state in the host (<c>CustomState</c>, read back after a restart). Never throws.
    /// </summary>
    public Task UpdateAsync(string widgetId, WidgetSize size, WidgetViewState state, bool refreshIfStale, CancellationToken ct) =>
        UpdateCoreAsync(widgetId, size, () => state, refreshIfStale, ct);

    /// <summary>
    /// Same as <see cref="UpdateAsync(string, WidgetSize, WidgetViewState, bool, CancellationToken)"/> with the state
    /// read by <paramref name="latestState"/> once the update holds the gate: of several updates queued for one widget
    /// (rapid "Next" taps), whichever runs last pushes the latest state, never an older one. Never throws.
    /// </summary>
    public Task UpdateAsync(string widgetId, WidgetSize size, Func<WidgetViewState> latestState, bool refreshIfStale, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(latestState);
        return UpdateCoreAsync(widgetId, size, latestState, refreshIfStale, ct);
    }

    /// <summary>State kept by the host for <paramref name="widgetId"/>; <see cref="WidgetViewState.Default"/> when none or unreadable.</summary>
    public static WidgetViewState ReadState(string widgetId)
    {
        if (string.IsNullOrEmpty(widgetId)) return WidgetViewState.Default;
        try
        {
            return WidgetViewState.Parse(WidgetManager.GetDefault().GetWidgetInfo(widgetId)?.CustomState);
        }
        catch
        {
            // No Widgets board, widget deleted meanwhile...
            return WidgetViewState.Default;
        }
    }

    /// <summary>Pinned xRate widgets (id, card size); empty without a Widgets board.</summary>
    public static IReadOnlyList<(string Id, WidgetSize Size)> ReadPinnedWidgets() =>
        ReadPinnedWidgetStates().Select(w => (w.Id, w.Size)).ToList();

    /// <summary>Pinned xRate widgets (id, card size, state kept by the host); empty without a Widgets board.</summary>
    public static IReadOnlyList<(string Id, WidgetSize Size, WidgetViewState State)> ReadPinnedWidgetStates()
    {
        var result = new List<(string, WidgetSize, WidgetViewState)>();
        try
        {
            foreach (var info in WidgetManager.GetDefault().GetWidgetInfos())
            {
                var context = info.WidgetContext;
                if (!string.Equals(context.DefinitionId, DefinitionId, StringComparison.Ordinal)) continue;
                result.Add((context.Id, WidgetSizeMapper.ToCard(context.Size), WidgetViewState.Parse(info.CustomState)));
            }
        }
        catch
        {
            // No Widgets board (Windows 10, Web Experience Pack missing) or unpackaged run.
        }
        return result;
    }

    /// <summary>
    /// End of process: later updates are no-ops. The gate is NOT disposed: an update still running would call
    /// <c>Release</c> on a disposed semaphore (ObjectDisposedException); a SemaphoreSlim without a wait handle
    /// holds no unmanaged resource.
    /// </summary>
    public void Dispose() => Volatile.Write(ref _disposed, true);

    /// <param name="stateOf">State to show and store, read under the gate; null: the one kept by the host.</param>
    private async Task UpdateCoreAsync(string widgetId, WidgetSize size, Func<WidgetViewState>? stateOf, bool refreshIfStale, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(widgetId)) return;
        if (!await EnterAsync(ct).ConfigureAwait(false)) return;
        try
        {
            WidgetViewState? state = stateOf?.Invoke();
            // Without an explicit state, the one kept by the host (read under the gate, after any pending write).
            var cardState = CardStateOf(size, state ?? ReadState(widgetId));
            string data = await _composer.ComposeJsonAsync(size, cardState, refreshIfStale, ct).ConfigureAwait(false);
            Push(widgetId, size, data, state?.ToText());
        }
        catch
        {
            // Never throws (contract).
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Only the small card depends on the state: medium and large share one composition.</summary>
    private static WidgetViewState CardStateOf(WidgetSize size, WidgetViewState state) =>
        size == WidgetSize.Small ? state : WidgetViewState.Default;

    private async Task<bool> EnterAsync(CancellationToken ct)
    {
        if (Volatile.Read(ref _disposed)) return false;
        try
        {
            await _gate.WaitAsync(ct).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException)
        {
            return false;
        }
    }

    /// <param name="customState">State to store; null leaves the one kept by the host unchanged.</param>
    private static void Push(string widgetId, WidgetSize size, string data, string? customState)
    {
        try
        {
            var options = new WidgetUpdateRequestOptions(widgetId)
            {
                Template = WidgetTemplates.Get(size),
                Data = data
            };
            if (customState is not null) options.CustomState = customState;
            WidgetManager.GetDefault().UpdateWidget(options);
        }
        catch
        {
            // Widget deleted meanwhile, board unavailable...
        }
    }
}
