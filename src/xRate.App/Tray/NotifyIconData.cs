using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace xRate.App.Tray;

/// <summary>
/// NOTIFYICONDATAW, version complète (Vista+). Structure entièrement blittable (tampons de caractères en
/// tableaux en ligne de ushort, sans code unsafe) : passée par référence épinglée, aucune marshalisation,
/// compatible découpage/AOT. Taille 976 octets en x64 et ARM64 (alignement naturel, LayoutKind.Sequential).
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

    /// <summary>Taille attendue de NOTIFYICONDATAW en 64 bits (x64, ARM64).</summary>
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

    /// <summary>Copie <paramref name="text"/> tronqué, terminé par un zéro, dans <paramref name="buffer"/>.</summary>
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
