using System;
using System.Diagnostics;
using Microsoft.Win32;

namespace xRate.App.Tray;

/// <summary>
/// Taskbar (notification area) theme: SystemUsesLightTheme under
/// HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize (1 = light). Missing or unreadable: dark.
/// </summary>
public static class TaskbarTheme
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string SystemUsesLightThemeValue = "SystemUsesLightTheme";

    /// <summary>True if the taskbar is light.</summary>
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
