using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Windows.Widgets.Providers;
using xRate.Core.Widgets;
using xRate.Presentation.Abstractions;

namespace xRate.App.Widgets;

/// <summary>
/// Pushes the xRate card to the widgets pinned in the Windows Widgets board (<see cref="WidgetManager"/>):
/// template of <see cref="WidgetTemplates"/> + data JSON of <see cref="IWidgetCardComposer"/>.
/// Used by the widget provider, the background task and the app (after a sync). No state per widget: the list
/// and sizes are read from <see cref="WidgetManager.GetWidgetInfos"/> on every refresh.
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
        var targets = ReadPinnedWidgets();
        if (targets.Count == 0) return;

        if (!await EnterAsync(ct).ConfigureAwait(false)) return;
        try
        {
            // One composition per size (all widgets of a size show the same card).
            var dataBySize = new Dictionary<WidgetSize, string>();
            foreach (var (id, size) in targets)
            {
                if (!dataBySize.TryGetValue(size, out var data))
                {
                    data = await _composer.ComposeJsonAsync(size, refreshIfStale, ct).ConfigureAwait(false);
                    dataBySize[size] = data;
                    refreshIfStale = false; // the cache is fresh after the first composition
                }
                Push(id, size, data);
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

    /// <summary>Updates the widget <paramref name="widgetId"/> of <paramref name="size"/>. Never throws.</summary>
    public async Task UpdateAsync(string widgetId, WidgetSize size, bool refreshIfStale, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(widgetId)) return;
        if (!await EnterAsync(ct).ConfigureAwait(false)) return;
        try
        {
            string data = await _composer.ComposeJsonAsync(size, refreshIfStale, ct).ConfigureAwait(false);
            Push(widgetId, size, data);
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

    /// <summary>Pinned xRate widgets (id, card size); empty without a Widgets board.</summary>
    public static IReadOnlyList<(string Id, WidgetSize Size)> ReadPinnedWidgets()
    {
        var result = new List<(string, WidgetSize)>();
        try
        {
            foreach (var info in WidgetManager.GetDefault().GetWidgetInfos())
            {
                var context = info.WidgetContext;
                if (!string.Equals(context.DefinitionId, DefinitionId, StringComparison.Ordinal)) continue;
                result.Add((context.Id, WidgetSizeMapper.ToCard(context.Size)));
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

    private static void Push(string widgetId, WidgetSize size, string data)
    {
        try
        {
            var options = new WidgetUpdateRequestOptions(widgetId)
            {
                Template = WidgetTemplates.Get(size),
                Data = data
            };
            WidgetManager.GetDefault().UpdateWidget(options);
        }
        catch
        {
            // Widget deleted meanwhile, board unavailable...
        }
    }
}
