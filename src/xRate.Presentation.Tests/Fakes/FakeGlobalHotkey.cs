using xRate.Core.Settings;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Raccourci global de test : combinaisons « prises » configurables, appels enregistrés.</summary>
internal sealed class FakeGlobalHotkey : IGlobalHotkey
{
    public event EventHandler<int>? Pressed;

    /// <summary>Combinaisons refusées (Conflict).</summary>
    public HashSet<(HotkeyModifiers Modifiers, int Key)> Taken { get; } = [];

    /// <summary>Si non null, tout enregistrement renvoie ce résultat.</summary>
    public HotkeyRegistration? ForcedResult { get; set; }

    /// <summary>Raccourci enregistré par identifiant.</summary>
    public Dictionary<int, (HotkeyModifiers Modifiers, int Key)> Registered { get; } = [];

    public List<string> Calls { get; } = [];

    public HotkeyRegistration Register(int id, HotkeyModifiers modifiers, int key)
    {
        Calls.Add($"Register:{id}:{modifiers}:{key}");
        // Comme le service réel : l'ancien raccourci de cet id est retiré avant l'essai.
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
