using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using xRate.App.Interop;
using xRate.Presentation.Abstractions;

namespace xRate.App.Services;

/// <summary>
/// <see cref="IClipboardReader"/> over Win32 (phase 7b §2.3, Lot 0 finding T0.3): <c>OpenClipboard</c> +
/// <c>GetClipboardData(CF_UNICODETEXT)</c> + <c>GlobalLock</c>, which works without the focus (the WinRT
/// <c>Clipboard.GetContent</c> requires it). The clipboard is retried a few times when another app holds it open.
/// Only a single line of at most <see cref="MaxLength"/> characters (after trimming) is returned.
/// The text read is NEVER logged. <see cref="TryCopySelection"/> is delegated to <see cref="SelectionCopier"/>.
/// </summary>
public sealed class ClipboardReader : IClipboardReader
{
    /// <summary>Longest text returned (after trimming); a longer one is not an amount to convert.</summary>
    public const int MaxLength = 200;

    private const uint CF_UNICODETEXT = 13;
    private const int OpenAttempts = 5;
    private const int OpenRetryDelayMs = 15;

    // Characters read at most from the global memory block: enough to trim surrounding blanks, never the whole
    // content of a huge clipboard.
    private const int ReadCap = 4096;

    private readonly Func<nint>? _ownerHandle;

    /// <param name="ownerHandle">
    /// Window that opens the clipboard (the <see cref="HiddenWindow"/> handle, T0.3); null or 0 opens it for the
    /// current task, which works too.
    /// </param>
    public ClipboardReader(Func<nint>? ownerHandle = null)
    {
        _ownerHandle = ownerHandle;
    }

    public string? TryGetText()
    {
        try
        {
            if (!IsClipboardFormatAvailable(CF_UNICODETEXT)) return null;

            nint owner = _ownerHandle?.Invoke() ?? 0;
            if (!TryOpen(owner)) return null;

            string? raw;
            try
            {
                raw = ReadUnicodeText();
            }
            finally
            {
                CloseClipboard();
            }

            return raw is null ? null : Normalize(raw);
        }
        catch (Exception ex)
        {
            // Never the text: only the kind of failure.
            Debug.WriteLine($"ClipboardReader: read failed ({ex.GetType().Name}).");
            return null;
        }
    }

    public bool TryCopySelection(TimeSpan timeout) => SelectionCopier.TryCopy(timeout);

    /// <summary>
    /// Trimmed single line of at most <see cref="MaxLength"/> characters; null when empty, multi-line or too long
    /// (a truncated text could convert something else than what was copied).
    /// </summary>
    internal static string? Normalize(string raw)
    {
        if (raw.Length >= ReadCap) return null;
        string text = raw.Trim();
        if (text.Length == 0 || text.Length > MaxLength) return null;
        if (text.AsSpan().IndexOfAny('\r', '\n') >= 0) return null;
        return text;
    }

    private static bool TryOpen(nint owner)
    {
        for (int attempt = 0; attempt < OpenAttempts; attempt++)
        {
            if (OpenClipboard(owner)) return true;
            Thread.Sleep(OpenRetryDelayMs);
        }
        Debug.WriteLine($"ClipboardReader: clipboard busy (error {Marshal.GetLastPInvokeError()}).");
        return false;
    }

    /// <summary>CF_UNICODETEXT of the open clipboard, cut at the terminating NUL and at <see cref="ReadCap"/>.</summary>
    private static string? ReadUnicodeText()
    {
        nint handle = GetClipboardData(CF_UNICODETEXT);
        if (handle == 0) return null;

        nint data = GlobalLock(handle);
        if (data == 0) return null;
        try
        {
            long bytes = (long)GlobalSize(handle);
            int chars = (int)Math.Min(bytes / sizeof(char), ReadCap);
            if (chars <= 0) return null;

            string text = Marshal.PtrToStringUni(data, chars);
            int nul = text.IndexOf('\0');
            return nul >= 0 ? text[..nul] : text;
        }
        finally
        {
            GlobalUnlock(handle);
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsClipboardFormatAvailable(uint format);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool OpenClipboard(nint hWndNewOwner);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint GetClipboardData(uint uFormat);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint GlobalLock(nint hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalUnlock(nint hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nuint GlobalSize(nint hMem);
}
