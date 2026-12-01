using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace xRate.App.Tray;

/// <summary>
/// HICON de l'icône de notification, chargé depuis les PNG « unplated » de Assets (CreateIconFromResourceEx accepte
/// le format PNG) à la taille SM_CXSMICON du ppp donné ; variante « lightunplated » (glyphe sombre) quand la barre des
/// tâches est claire (<see cref="TaskbarTheme"/>). Repli : icône système IDI_APPLICATION (partagée, jamais détruite).
/// </summary>
public sealed class TrayIconImage : IDisposable
{
    private const int SM_CXSMICON = 49;
    private const int SM_CYSMICON = 50;
    private const uint IconResourceVersion = 0x00030000;
    private const nint IDI_APPLICATION = 32512;

    // Tailles disponibles dans Assets (croissantes) et nom du fichier correspondant.
    private static readonly (int Size, string File)[] Candidates =
    [
        (16, "Square44x44Logo.altform-unplated_targetsize-16.png"),
        (24, "Square44x44Logo.targetsize-24_altform-unplated.png"),
        (32, "Square44x44Logo.altform-unplated_targetsize-32.png"),
        (48, "Square44x44Logo.altform-unplated_targetsize-48.png"),
        (256, "Square44x44Logo.altform-unplated_targetsize-256.png"),
    ];

    // Variante pour barre des tâches claire.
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

    /// <summary>HICON (0 après <see cref="Dispose"/>).</summary>
    public nint Handle { get; private set; }

    /// <summary>Vrai si l'icône vient de Assets (faux : repli système).</summary>
    public bool IsFromAssets => _owned;

    /// <summary>Charge l'icône pour le ppp de <paramref name="hwnd"/> (96 si la fenêtre est inconnue) et le thème de la barre.</summary>
    public static TrayIconImage LoadForWindow(nint hwnd)
    {
        uint dpi = hwnd != 0 ? GetDpiForWindow(hwnd) : 0;
        return Load(dpi == 0 ? 96u : dpi);
    }

    /// <summary>Charge l'icône à la taille SM_CXSMICON × SM_CYSMICON pour <paramref name="dpi"/> et le thème actuel de la barre.</summary>
    public static TrayIconImage Load(uint dpi) => Load(dpi, TaskbarTheme.IsLight());

    /// <summary>Charge l'icône pour <paramref name="dpi"/> ; <paramref name="lightTaskbar"/> : variante pour barre claire.</summary>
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

    /// <summary>Plus petit fichier au moins aussi grand que la taille demandée (sinon le plus grand).</summary>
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
