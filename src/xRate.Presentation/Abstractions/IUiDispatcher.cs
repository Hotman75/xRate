namespace xRate.Presentation.Abstractions;

/// <summary>Access to the UI thread, without a WinUI dependency (DispatcherQueue on the app side).</summary>
public interface IUiDispatcher
{
    /// <summary>True if the caller is already on the UI thread.</summary>
    bool HasThreadAccess { get; }

    /// <summary>
    /// Schedules <paramref name="action"/> on the UI thread. False if it could not be queued
    /// (queue shut down when the app closes): it will never run.
    /// </summary>
    bool Post(Action action);
}
