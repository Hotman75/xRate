using xRate.Core.Settings;

namespace xRate.Presentation.Abstractions;

/// <summary>Raccourci clavier global (RegisterHotKey côté app).</summary>
public interface IGlobalHotkey
{
    /// <summary>Enregistre (ou remplace) le raccourci <paramref name="id"/>.</summary>
    /// <param name="id">Identifiant du raccourci (un seul aujourd'hui).</param>
    /// <param name="modifiers">Touches modificatrices.</param>
    /// <param name="key">Code de touche virtuelle Win32 (VK_*).</param>
    HotkeyRegistration Register(int id, HotkeyModifiers modifiers, int key);

    /// <summary>Retire le raccourci <paramref name="id"/> ; sans effet s'il n'est pas enregistré.</summary>
    void Unregister(int id);

    /// <summary>Levé quand un raccourci enregistré est pressé (argument : son identifiant).</summary>
    event EventHandler<int>? Pressed;
}
