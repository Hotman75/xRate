using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace xRate.App.Interop;

/// <summary>
/// Copies the selection of the foreground app by a simulated Ctrl+C (phase 7b §2.3, option "Convert the selected
/// text"): waits for the modifiers of the shortcut to be released (otherwise Ctrl+C would arrive as Ctrl+Alt+C and
/// trigger the hotkey again), sends Ctrl+C with <c>SendInput</c>, then waits for <c>GetClipboardSequenceNumber</c>
/// to change. Blocks the calling thread (polling every <see cref="PollDelayMs"/> ms). Never throws.
/// Limit: an elevated foreground app ignores the input (UIPI) → false after the timeout.
/// </summary>
internal static class SelectionCopier
{
    /// <summary>Longest wait for the user to release Ctrl/Alt/Shift/Win (not counted in the clipboard timeout).</summary>
    public static readonly TimeSpan ModifierReleaseTimeout = TimeSpan.FromSeconds(1);

    private const int PollDelayMs = 10;

    private const uint INPUT_KEYBOARD = 1;
    private const uint KEYEVENTF_KEYUP = 0x0002;
    private const ushort VK_SHIFT = 0x10;
    private const ushort VK_CONTROL = 0x11;
    private const ushort VK_MENU = 0x12;
    private const ushort VK_LWIN = 0x5B;
    private const ushort VK_RWIN = 0x5C;
    private const ushort VK_C = 0x43;

    private static readonly ushort[] Modifiers = [VK_CONTROL, VK_MENU, VK_SHIFT, VK_LWIN, VK_RWIN];

    /// <summary>
    /// True when the clipboard changed within <paramref name="timeout"/> after the simulated Ctrl+C; false when the
    /// modifiers stayed pressed, the input was refused or nothing was copied in time.
    /// </summary>
    public static bool TryCopy(TimeSpan timeout)
    {
        try
        {
            if (!WaitForModifiersReleased(ModifierReleaseTimeout)) return false;

            uint before = GetClipboardSequenceNumber();
            if (!SendCtrlC()) return false;

            return WaitForClipboardChange(before, timeout);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"SelectionCopier: failed ({ex.GetType().Name}).");
            return false;
        }
    }

    private static bool WaitForModifiersReleased(TimeSpan timeout)
    {
        var watch = Stopwatch.StartNew();
        while (AnyModifierDown())
        {
            if (watch.Elapsed >= timeout) return false;
            Thread.Sleep(PollDelayMs);
        }
        return true;
    }

    private static bool AnyModifierDown()
    {
        foreach (ushort vk in Modifiers)
        {
            // High bit: key currently down.
            if ((GetAsyncKeyState(vk) & 0x8000) != 0) return true;
        }
        return false;
    }

    private static bool WaitForClipboardChange(uint before, TimeSpan timeout)
    {
        var watch = Stopwatch.StartNew();
        while (true)
        {
            if (GetClipboardSequenceNumber() != before) return true;
            if (watch.Elapsed >= timeout) return false;
            Thread.Sleep(PollDelayMs);
        }
    }

    private static bool SendCtrlC()
    {
        INPUT[] inputs =
        [
            Key(VK_CONTROL, keyUp: false),
            Key(VK_C, keyUp: false),
            Key(VK_C, keyUp: true),
            Key(VK_CONTROL, keyUp: true),
        ];
        int size = Marshal.SizeOf<INPUT>();
        uint sent = SendInput((uint)inputs.Length, inputs, size);
        if (sent == inputs.Length) return true;

        // Partly sent (input blocked midway): never leave Ctrl or C stuck down.
        if (sent > 0)
        {
            INPUT[] release = [Key(VK_C, keyUp: true), Key(VK_CONTROL, keyUp: true)];
            SendInput((uint)release.Length, release, size);
        }
        Debug.WriteLine($"SelectionCopier: SendInput sent {sent}/{inputs.Length} (error {Marshal.GetLastPInvokeError()}).");
        return false;
    }

    private static INPUT Key(ushort vk, bool keyUp) => new()
    {
        type = INPUT_KEYBOARD,
        u = new InputUnion { ki = new KEYBDINPUT { wVk = vk, dwFlags = keyUp ? KEYEVENTF_KEYUP : 0 } },
    };

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public InputUnion u;
    }

    // The union must be as large as its biggest member (MOUSEINPUT) for cbSize to match the native INPUT.
    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public nint dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public nint dwExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, [In] INPUT[] pInputs, int cbSize);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    private static extern uint GetClipboardSequenceNumber();
}
