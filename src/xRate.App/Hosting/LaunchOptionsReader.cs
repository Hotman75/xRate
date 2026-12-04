using System;
using Microsoft.Windows.AppLifecycle;
using xRate.Presentation.Launch;

namespace xRate.App.Hosting;

/// <summary>
/// Reads the launch options of the process: command line arguments (without the executable) and the
/// XRATE_DEMO environment variable, interpreted by <see cref="LaunchOptionsParser"/>.
/// Arguments are only read for a Launch activation: never demo mode through a URI (xrate://),
/// a file or any other activation (only the local variable is still read).
/// </summary>
public static class LaunchOptionsReader
{
    /// <summary>Name of the environment variable read in addition to the arguments.</summary>
    public const string DemoEnvironmentVariable = "XRATE_DEMO";

    public static LaunchOptions Read()
    {
        string[] args = [];
        if (IsLaunchActivation())
        {
            string[] all = Environment.GetCommandLineArgs();
            if (all.Length > 1) args = all[1..];
        }
        return LaunchOptionsParser.Parse(args, Environment.GetEnvironmentVariable(DemoEnvironmentVariable));
    }

    /// <summary>True for a plain launch; false for protocol and other activations, or when the kind is unknown.</summary>
    private static bool IsLaunchActivation()
    {
        try
        {
            return AppInstance.GetCurrent().GetActivatedEventArgs().Kind == ExtendedActivationKind.Launch;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
