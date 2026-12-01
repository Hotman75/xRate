using System;
using System.Threading;
using System.Threading.Tasks;
using Windows.ApplicationModel.Background;
using xRate.App.Com;
using xRate.Presentation.Abstractions;
using WinAppSdkTaskBuilder = Microsoft.Windows.ApplicationModel.Background.BackgroundTaskBuilder;

namespace xRate.App.Background;

/// <summary>
/// Registers the hourly background alert check (<see cref="TaskName"/>): <c>TimeTrigger(60, false)</c> +
/// <c>InternetAvailable</c>, entry point = COM class <see cref="RateCheckTask"/> (<see cref="ComClassIds.BackgroundTaskClsid"/>).
/// </summary>
/// <remarks>
/// Uses the Windows App SDK builder: the native Windows builder with SetTaskEntryPointClsid fails (0x80070032) and
/// ApplicationTrigger never runs in a Windows App SDK app (prototypes/WidgetProto/README.md, pitfall 3).
/// The manifest must declare <c>windows.backgroundTasks</c> and the UniversalBGTask <c>inProcessServer</c>.
/// </remarks>
public sealed class BackgroundAlertTaskRegistrar : IBackgroundAlertTask
{
    /// <summary>
    /// Name of the registered task (also visible with <c>Get-AppBackgroundTask</c>). Versioned: change the suffix when
    /// the trigger, conditions or entry point change; registrations under an older name (<see cref="TaskNamePrefix"/>)
    /// are then removed and replaced instead of being kept as they are.
    /// </summary>
    public const string TaskName = TaskNamePrefix + ".v1";

    /// <summary>Common prefix of every name this app has used for the task (current and obsolete).</summary>
    public const string TaskNamePrefix = "xRate.RateCheck";

    /// <summary>Period of the time trigger, in minutes (Windows minimum: 15).</summary>
    public const uint FreshnessMinutes = 60;

    public bool IsRegistered
    {
        get
        {
            try
            {
                return FindRegistration() is not null;
            }
            catch
            {
                return false;
            }
        }
    }

    public async Task<BackgroundAccess> RegisterAsync(CancellationToken ct)
    {
        try
        {
            var status = await BackgroundExecutionManager.RequestAccessAsync().AsTask(ct).ConfigureAwait(false);
            var access = ToAccess(status);
            if (access != BackgroundAccess.Granted) return access;

            UnregisterObsolete();
            if (FindRegistration() is not null) return BackgroundAccess.Granted;

            ct.ThrowIfCancellationRequested();
            var builder = new WinAppSdkTaskBuilder { Name = TaskName };
            builder.SetTrigger(new TimeTrigger(FreshnessMinutes, false));
            builder.AddCondition(new SystemCondition(SystemConditionType.InternetAvailable));
            builder.SetTaskEntryPointClsid(ComClassIds.BackgroundTaskClsid);
            builder.Register();
            return BackgroundAccess.Granted;
        }
        catch (OperationCanceledException)
        {
            return BackgroundAccess.Unavailable;
        }
        catch
        {
            // Unpackaged run, unsupported system, missing manifest declaration...
            return BackgroundAccess.Unavailable;
        }
    }

    /// <remarks>
    /// <c>Unregister(false)</c>: a running instance is NOT cancelled. The task itself calls this when its check
    /// disables the last one-shot alert; cancelling would abort it before it notifies and pushes the widget.
    /// </remarks>
    public void Unregister()
    {
        try
        {
            foreach (var registration in BackgroundTaskRegistration.AllTasks.Values)
            {
                if (IsOwnName(registration.Name)) registration.Unregister(false);
            }
        }
        catch
        {
            // Never throws (contract).
        }
    }

    /// <summary>Removes registrations left by an older version (other name with the same prefix).</summary>
    private static void UnregisterObsolete()
    {
        foreach (var registration in BackgroundTaskRegistration.AllTasks.Values)
        {
            if (IsOwnName(registration.Name) && !string.Equals(registration.Name, TaskName, StringComparison.Ordinal))
                registration.Unregister(false);
        }
    }

    private static bool IsOwnName(string? name) =>
        name is not null && name.StartsWith(TaskNamePrefix, StringComparison.Ordinal);

    private static IBackgroundTaskRegistration? FindRegistration()
    {
        foreach (var registration in BackgroundTaskRegistration.AllTasks.Values)
        {
            if (string.Equals(registration.Name, TaskName, StringComparison.Ordinal)) return registration;
        }
        return null;
    }

    private static BackgroundAccess ToAccess(BackgroundAccessStatus status) => status switch
    {
        BackgroundAccessStatus.AlwaysAllowed or BackgroundAccessStatus.AllowedSubjectToSystemPolicy => BackgroundAccess.Granted,
        BackgroundAccessStatus.Unspecified => BackgroundAccess.Unavailable,
        _ => BackgroundAccess.Denied
    };
}
