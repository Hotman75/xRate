namespace xRate.Presentation.Tests.Store;

/// <summary>
/// Source unique des limites des fiches Store (PHASE9 §2.1). Comptage en <see cref="string.Length"/>.
/// </summary>
/// <remarks>
/// T0.1 (2026-12-02) : confirmé sur learn.microsoft.com (« add-and-edit-store-listing-info » : description, description courte,
/// fonctionnalités, What's new ; « screenshots-and-images » : captures, légendes). Mots-clés et copyright ne sont pas
/// documentés en ligne : valeurs prudentes (Partner Center accepte 7 termes de 40 caractères, 21 mots ; on garde 30).
/// Les « règles projet » sont plus strictes que Partner Center, par choix éditorial (lisibilité, débordement ja/zh/de).
/// </remarks>
internal static class StoreListingLimits
{
    /// <summary>Description courte : limite Partner Center (confirmé).</summary>
    public const int ShortDescriptionMax = 1_000;

    /// <summary>Description courte : règle projet (visible sans « Plus »).</summary>
    public const int ShortDescriptionProjectMax = 270;

    /// <summary>Description (confirmé).</summary>
    public const int DescriptionMax = 10_000;

    /// <summary>Nombre de fonctionnalités (confirmé).</summary>
    public const int FeatureCountMax = 20;

    /// <summary>Longueur d'une fonctionnalité (confirmé).</summary>
    public const int FeatureLengthMax = 200;

    /// <summary>Nombre de mots-clés (« search terms », non documenté : valeur prudente).</summary>
    public const int KeywordCountMax = 7;

    /// <summary>Longueur d'un mot-clé (non documenté : prudent, Partner Center accepte 40).</summary>
    public const int KeywordLengthMax = 30;

    /// <summary>Mots distincts sur l'ensemble des mots-clés (non documenté).</summary>
    public const int KeywordDistinctWordsMax = 21;

    /// <summary>« What's new » (confirmé).</summary>
    public const int WhatsNewMax = 1_500;

    /// <summary>Copyright (non documenté : valeur prudente).</summary>
    public const int CopyrightMax = 200;

    /// <summary>Légende de capture : limite Partner Center (confirmé).</summary>
    public const int CaptionMax = 200;

    /// <summary>Légende de capture : règle projet (titre de planche, débordement ja/zh/de).</summary>
    public const int CaptionProjectMax = 60;

    /// <summary>Taille d'une capture PNG (confirmé).</summary>
    public const long ScreenshotMaxBytes = 50L * 1024 * 1024;

    /// <summary>Dimensions minimales d'une capture bureau (confirmé).</summary>
    public const int ScreenshotMinWidth = 1366;

    /// <inheritdoc cref="ScreenshotMinWidth"/>
    public const int ScreenshotMinHeight = 768;

    /// <summary>Dimensions maximales d'une capture bureau (confirmé).</summary>
    public const int ScreenshotMaxWidth = 3840;

    /// <inheritdoc cref="ScreenshotMaxWidth"/>
    public const int ScreenshotMaxHeight = 2160;

    /// <summary>Nombre de captures par fiche et par langue (confirmé).</summary>
    public const int ScreenshotCountMin = 1;

    /// <inheritdoc cref="ScreenshotCountMin"/>
    public const int ScreenshotCountMax = 10;
}
