namespace xRate.Core.Settings;

/// <summary>
/// Décide s'il faut afficher (une seule fois) la demande de note : au moins
/// <see cref="MinConversions"/> conversions réussies sur au moins <see cref="MinActiveDays"/>
/// jours distincts, jamais si déjà demandée, jamais en mode démo.
/// Modifie l'état <see cref="RatingState"/> fourni (à sauvegarder par l'appelant).
/// </summary>
public sealed class RatingPolicy
{
    public const int MinConversions = 10;
    public const int MinActiveDays = 3;

    private readonly RatingState _state;

    public RatingPolicy(RatingState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        _state = state;
    }

    /// <summary>Counts a successful conversion made on <paramref name="today"/> (local day).</summary>
    public void RecordConversion(DateOnly today)
    {
        if (_state.ConversionCount < int.MaxValue) _state.ConversionCount++;

        // Seul un jour postérieur au dernier compté s'ajoute : un retour en arrière de l'horloge ne compte pas deux fois.
        if (_state.LastActiveDay is not { } last || today > last)
        {
            if (_state.ActiveDays < int.MaxValue) _state.ActiveDays++;
            _state.LastActiveDay = today;
        }
    }

    /// <summary>True when the rating prompt should be shown now.</summary>
    public bool ShouldPrompt(bool isDemoMode)
    {
        if (isDemoMode) return false;
        if (_state.PromptedUtc != null) return false;
        return _state.ConversionCount >= MinConversions && _state.ActiveDays >= MinActiveDays;
    }

    /// <summary>Records that the prompt was shown: it will never be shown again.</summary>
    public void MarkPrompted(DateTime utcNow)
    {
        _state.PromptedUtc = utcNow.Kind == DateTimeKind.Utc ? utcNow : utcNow.ToUniversalTime();
    }
}
