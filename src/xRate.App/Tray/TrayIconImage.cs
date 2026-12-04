using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace xRate.App.Tray;

/// <summary>
/// HICON of the notification icon, loaded from the "unplated" PNGs of Assets (CreateIconFromResourceEx accepts
/// the PNG format) at the SM_CXSMICON size of the given DPI; "lightunplated" variant (dark glyph) when the
/// taskbar is light (<see cref="TaskbarTheme"/>). Fallback: system icon IDI_APPLICATION (shared, never destroyed).
/// </summary>
public sealed class TrayIconImage : IDisposable
{
    private const int SM_CXSMICON = 49;
    private const int SM_CYSMICON = 50;
    private const uint IconResourceVersion = 0x00030000;
    private const nint IDI_APPLICATION = 32512;

    // Sizes available in Assets (ascending) and corresponding file name.
    private static readonly (int Size, string File)[] Candidates =
    [
        (16, "Square44x44Logo.altform-unplated_targetsize-16.png"),
        (24, "Square44x44Logo.targetsize-24_altform-unplated.png"),
        (32, "Square44x44Logo.altform-unplated_targetsize-32.png"),
        (48, "Square44x44Logo.altform-unplated_targetsize-48.png"),
        (256, "Square44x44Logo.altform-unplated_targetsize-256.png"),
    ];

    // Variant for a light taskbar.
    private static readonly (int Size, string File)[] LightCandidates =
    [
        (16, "Square44x44Logo.altform-lightunplated_targetsize-16.png"),
        (24, "Square44x44Logo.altform-lightunplated_targetsize-24.png"),
        (32, "Square44x44Logo.altform-lightunplated_targetsize-32.png"),
        (48, "Square44x44Logo.altform-lightunplated_targetsize-48.png"),
        (256, "Square44x44Logo.altform-lightunplated_targetsize-256.png"),
    ];

    private readonly bool _owned;
    private bool _disposed;

    private TrayIconImage(nint handle, bool owned)
    {
        Handle = handle;
        _owned = owned;
    }

    /// <summary>HICON (0 after <see cref="Dispose"/>).</summary>
    public nint Handle { get; private set; }

    /// <summary>True if the icon comes from Assets (false: system fallback).</summary>
    public bool IsFromAssets => _owned;

    /// <summary>Loads the icon for the DPI of <paramref name="hwnd"/> (96 if the window is unknown) and the taskbar theme.</summary>
    public static TrayIconImage LoadForWindow(nint hwnd)
    {
        uint dpi = hwnd != 0 ? GetDpiForWindow(hwnd) : 0;
        return Load(dpi == 0 ? 96u : dpi);
    }

    /// <summary>Loads the icon at the SM_CXSMICON × SM_CYSMICON size for <paramref name="dpi"/> and the current taskbar theme.</summary>
    public static TrayIconImage Load(uint dpi) => Load(dpi, TaskbarTheme.IsLight());

    /// <summary>Loads the icon for <paramref name="dpi"/>; <paramref name="lightTaskbar"/>: variant for a light taskbar.</summary>
    public static TrayIconImage Load(uint dpi, bool lightTaskbar)
    {
        int width = GetSystemMetricsForDpi(SM_CXSMICON, dpi);
        int height = GetSystemMetricsForDpi(SM_CYSMICON, dpi);
        if (width <= 0) width = (int)Math.Round(16 * dpi / 96.0);
        if (height <= 0) height = width;

        nint icon = TryLoadFromAssets(width, height, lightTaskbar);
        if (icon != 0) return new TrayIconImage(icon, owned: true);

        return new TrayIconImage(LoadIconW(0, IDI_APPLICATION), owned: false);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_owned && Handle != 0) DestroyIcon(Handle);
        Handle = 0;
    }

    private static nint TryLoadFromAssets(int width, int height, bool lightTaskbar)
    {
        string file = PickFile(lightTaskbar ? LightCandidates : Candidates, Math.Max(width, height));
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", file);
        try
        {
            byte[] bytes = File.ReadAllBytes(path);
            nint icon = CreateIconFromResourceEx(bytes, (uint)bytes.Length, true, IconResourceVersion, width, height, 0);
            if (icon == 0)
                Debug.WriteLine($"TrayIconImage: CreateIconFromResourceEx failed ({Marshal.GetLastWin32Error()}) for {path}");
            return icon;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"TrayIconImage: cannot read {path}: {ex.Message}");
            return 0;
        }
    }

    /// <summary>Smallest file at least as large as the requested size (otherwise the largest).</summary>
    private static string PickFile((int Size, string File)[] candidates, int size)
    {
        foreach (var (candidateSize, file) in candidates)
        {
            if (candidateSize >= size) return file;
        }
        return candidates[^1].File;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint CreateIconFromResourceEx(byte[] presbits, uint dwResSize,
        [MarshalAs(UnmanagedType.Bool)] bool fIcon, uint dwVer, int cxDesired, int cyDesired, uint flags);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(nint hIcon);

    [DllImport("user32.dll", EntryPoint = "LoadIconW")]
    private static extern nint LoadIconW(nint hInstance, nint lpIconName);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetricsForDpi(int nIndex, uint dpi);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint hwnd);
}
