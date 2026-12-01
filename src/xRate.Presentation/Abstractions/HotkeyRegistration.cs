namespace xRate.Presentation.Abstractions;

/// <summary>Résultat de l'enregistrement d'un raccourci global.</summary>
public enum HotkeyRegistration
{
    /// <summary>Raccourci enregistré.</summary>
    Registered,

    /// <summary>Combinaison déjà prise par une autre application (Win32 ERROR_HOTKEY_ALREADY_REGISTERED, 1409).</summary>
    Conflict,

    /// <summary>Échec pour une autre raison.</summary>
    Failed
}
