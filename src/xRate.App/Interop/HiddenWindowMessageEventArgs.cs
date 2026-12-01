using System;

namespace xRate.App.Interop;

/// <summary>
/// Message Win32 reçu par la <see cref="HiddenWindow"/>. Un abonné qui traite le message pose
/// <see cref="Handled"/> (et éventuellement <see cref="Result"/>) ; sinon DefWindowProc est appelé.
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

    /// <summary>Vrai si un abonné a traité le message (DefWindowProc n'est alors pas appelé).</summary>
    public bool Handled { get; set; }

    /// <summary>Valeur renvoyée par la procédure de fenêtre si <see cref="Handled"/>.</summary>
    public nint Result { get; set; }
}
