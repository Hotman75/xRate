using System;
using Microsoft.Windows.AppLifecycle;
using xRate.Presentation.Launch;

namespace xRate.App.Hosting;

/// <summary>
/// Lit les options de lancement du processus : arguments de la ligne de commande (sans l'exécutable) et variable
/// d'environnement XRATE_DEMO, interprétés par <see cref="LaunchOptionsParser"/>.
/// Les arguments ne sont lus que pour une activation de type Launch : jamais de démo par une URI (xrate://),
/// un fichier ou toute autre activation (seule la variable, locale, reste lue).
/// </summary>
public static class LaunchOptionsReader
{
    /// <summary>Nom de la variable d'environnement lue en plus des arguments.</summary>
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
