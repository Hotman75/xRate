using System;
using System.Diagnostics;
using Microsoft.Win32;

namespace xRate.App.Tray;

/// <summary>
/// Thème de la barre des tâches (zone de notification) : SystemUsesLightTheme sous
/// HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize (1 = clair). Absent ou illisible : sombre.
/// </summary>
public static class TaskbarTheme
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string SystemUsesLightThemeValue = "SystemUsesLightTheme";

    /// <summary>Vrai si la barre des tâches est claire.</summary>
    public static bool IsLight()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
            return key?.GetValue(SystemUsesLightThemeValue) is int value && value == 1;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or System.IO.IOException)
        {
            Debug.WriteLine($"TaskbarTheme: not read: {ex.Message}");
            return false;
        }
    }
}
