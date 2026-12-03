using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Windows.ApplicationModel;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Shell;

namespace xRate.App.Hosting;

/// <summary>
/// Phase 11 (PHASE11.md §3.5): "start with Windows" over <see cref="StartupTask"/> (<c>windows.startupTask</c> of
/// Package.appxmanifest, <see cref="StartupTaskId.Value"/>). The system state is the only source of truth: read from
/// Windows on every call. Never throws; any failure reads as <see cref="StartupState.Unavailable"/>.
/// </summary>
public sealed class StartupTaskRegistration : IStartupRegistration
{
    private StartupTaskRegistration()
    {
    }

    /// <summary>Registration, or null without package identity (unpackaged run: StartupTask needs a package).</summary>
    public static StartupTaskRegistration? TryCreate() => HasPackageIdentity() ? new StartupTaskRegistration() : null;

    public async Task<StartupState> GetStateAsync()
    {
        var task = await GetTaskAsync();
        return task is null ? StartupState.Unavailable : Map(task.State);
    }

    public async Task<StartupState> RequestEnableAsync()
    {
        var task = await GetTaskAsync();
        if (task is null) return StartupState.Unavailable;
        try
        {
            // DisabledByUser and policies: no prompt, the state is returned unchanged.
            return Map(await task.RequestEnableAsync());
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"StartupTaskRegistration: RequestEnableAsync failed: {ex.Message}");
            return SafeState(task);
        }
    }

    public async Task<StartupState> DisableAsync()
    {
        // Fresh task: the state may have changed in Windows settings since the last read.
        var task = await GetTaskAsync();
        if (task is null) return StartupState.Unavailable;
        try
        {
            // Disable() is only allowed from Enabled (locked states are left to Windows settings / policies).
            if (task.State == StartupTaskState.Enabled) task.Disable();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"StartupTaskRegistration: Disable failed: {ex.Message}");
        }
        return SafeState(task);
    }

    /// <summary>The task declared in the manifest (fresh state each time), or null when Windows cannot give it.</summary>
    private static async Task<StartupTask?> GetTaskAsync()
    {
        try
        {
            return await StartupTask.GetAsync(StartupTaskId.Value);
        }
        catch (Exception ex)
        {
            // Task not declared (old manifest), unsupported system, no identity.
            Debug.WriteLine($"StartupTaskRegistration: StartupTask.GetAsync failed: {ex.Message}");
            return null;
        }
    }

    private static StartupState SafeState(StartupTask task)
    {
        try
        {
            return Map(task.State);
        }
        catch (Exception)
        {
            return StartupState.Unavailable;
        }
    }

    internal static StartupState Map(StartupTaskState state) => state switch
    {
        StartupTaskState.Disabled => StartupState.Disabled,
        StartupTaskState.Enabled => StartupState.Enabled,
        StartupTaskState.DisabledByUser => StartupState.DisabledByUser,
        StartupTaskState.DisabledByPolicy => StartupState.DisabledByPolicy,
        StartupTaskState.EnabledByPolicy => StartupState.EnabledByPolicy,
        _ => StartupState.Unavailable,
    };

    private static bool HasPackageIdentity()
    {
        try
        {
            return Package.Current?.Id is not null;
        }
        catch (Exception)
        {
            // InvalidOperationException (0x80073D54, APPMODEL_ERROR_NO_PACKAGE) outside a package.
            return false;
        }
    }
}
