namespace xRate.Presentation.ViewModels;

/// <summary>What choosing a currency in the picker does.</summary>
public enum CurrencyPickerMode
{
    /// <summary>Opened from the source card: the chosen currency becomes the source.</summary>
    ChangeSource,

    /// <summary>Opened from "Add currency": the chosen currency is appended to the favorites.</summary>
    AddFavorite
}
