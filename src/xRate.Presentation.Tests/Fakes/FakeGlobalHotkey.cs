using xRate.Core.Settings;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Test global hotkey: configurable "taken" combinations, recorded calls.</summary>
internal sealed class FakeGlobalHotkey : IGlobalHotkey
{
    public event EventHandler<int>? Pressed;

    /// <summary>Combinations refused (Conflict).</summary>
    public HashSet<(HotkeyModifiers Modifiers, int Key)> Taken { get; } = [];

    /// <summary>If not null, every registration returns this result.</summary>
    public HotkeyRegistration? ForcedResult { get; set; }

    /// <summary>Hotkey registered by identifier.</summary>
    public Dictionary<int, (HotkeyModifiers Modifiers, int Key)> Registered { get; } = [];

    public List<string> Calls { get; } = [];

    public HotkeyRegistration Register(int id, HotkeyModifiers modifiers, int key)
    {
        Calls.Add($"Register:{id}:{modifiers}:{key}");
        // Like the real service: the old hotkey of this id is removed before the attempt.
        Registered.Remove(id);
        var result = ForcedResult
            ?? (Taken.Contains((modifiers, key)) ? HotkeyRegistration.Conflict : HotkeyRegistration.Registered);
        if (result == HotkeyRegistration.Registered) Registered[id] = (modifiers, key);
        return result;
    }

    public void Unregister(int id)
    {
        Calls.Add($"Unregister:{id}");
        Registered.Remove(id);
    }

    public void Press(int id) => Pressed?.Invoke(this, id);
}
