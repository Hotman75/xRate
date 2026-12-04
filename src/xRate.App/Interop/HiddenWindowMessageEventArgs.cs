using System;

namespace xRate.App.Interop;

/// <summary>
/// Win32 message received by the <see cref="HiddenWindow"/>. A subscriber that handles the message sets
/// <see cref="Handled"/> (and possibly <see cref="Result"/>); otherwise DefWindowProc is called.
/// </summary>
public sealed class HiddenWindowMessageEventArgs : EventArgs
{
    public HiddenWindowMessageEventArgs(uint message, nint wParam, nint lParam)
    {
        Message = message;
        WParam = wParam;
        LParam = lParam;
    }

    public uint Message { get; }

    public nint WParam { get; }

    public nint LParam { get; }

    /// <summary>True if a subscriber handled the message (DefWindowProc is then not called).</summary>
    public bool Handled { get; set; }

    /// <summary>Value returned by the window procedure if <see cref="Handled"/>.</summary>
    public nint Result { get; set; }
}
