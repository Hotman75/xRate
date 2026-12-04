using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace xRate.App.Tray;

/// <summary>
/// NOTIFYICONDATAW, full version (Vista+). Fully blittable structure (character buffers as
/// inline ushort arrays, no unsafe code): passed by pinned reference, no marshalling,
/// trimming/AOT compatible. Size 976 bytes on x64 and ARM64 (natural alignment, LayoutKind.Sequential).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct NotifyIconData
{
    public uint cbSize;
    public nint hWnd;
    public uint uID;
    public uint uFlags;
    public uint uCallbackMessage;
    public nint hIcon;
    public CharBuffer128 szTip;
    public uint dwState;
    public uint dwStateMask;
    public CharBuffer256 szInfo;
    public uint uTimeoutOrVersion;
    public CharBuffer64 szInfoTitle;
    public uint dwInfoFlags;
    public Guid guidItem;
    public nint hBalloonIcon;

    /// <summary>Expected size of NOTIFYICONDATAW on 64-bit (x64, ARM64).</summary>
    internal const int ExpectedSize64 = 976;

    public static NotifyIconData Create(nint hwnd, uint id)
    {
        Debug.Assert(
            IntPtr.Size != 8 || Unsafe.SizeOf<NotifyIconData>() == ExpectedSize64,
            $"NOTIFYICONDATAW: {Unsafe.SizeOf<NotifyIconData>()} bytes instead of {ExpectedSize64}.");
        return new NotifyIconData
        {
            cbSize = (uint)Unsafe.SizeOf<NotifyIconData>(),
            hWnd = hwnd,
            uID = id,
        };
    }

    /// <summary>Copies <paramref name="text"/> truncated, zero-terminated, into <paramref name="buffer"/>.</summary>
    public static void Write(Span<ushort> buffer, string? text)
    {
        var chars = MemoryMarshal.Cast<ushort, char>(buffer);
        chars.Clear();
        if (string.IsNullOrEmpty(text)) return;
        var source = text.AsSpan(0, Math.Min(text.Length, chars.Length - 1));
        source.CopyTo(chars);
    }
}

[InlineArray(64)]
internal struct CharBuffer64
{
    private ushort _element0;
}

[InlineArray(128)]
internal struct CharBuffer128
{
    private ushort _element0;
}

[InlineArray(256)]
internal struct CharBuffer256
{
    private ushort _element0;
}
