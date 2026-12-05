namespace xRateExt.Json;

/// <summary>Inputs submitted by the settings form (ids of the Input.ChoiceSet fields).</summary>
internal sealed class SettingsFormInputs
{
    public string? DefaultFrom { get; set; }

    public string? DefaultTo { get; set; }

    public string? CopyDecimalSeparator { get; set; }
}
