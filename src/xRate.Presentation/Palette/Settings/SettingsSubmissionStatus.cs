namespace xRate.Presentation.Palette.Settings;

/// <summary>Outcome of reading the inputs submitted by the extension settings form (<see cref="SettingsSubmission"/>).</summary>
public enum SettingsSubmissionStatus
{
    /// <summary>Both codes read and offered by the form: they can be saved to settings.json v1.</summary>
    Valid,

    /// <summary>Inputs are not a JSON object (null, blank, malformed JSON, array…).</summary>
    InvalidInput,

    /// <summary>A field is absent, empty or not a string.</summary>
    MissingValue,

    /// <summary>A value is not a currency code, or not one of the codes offered by the form.</summary>
    InvalidCode,
}
