namespace xRate.Presentation.Tests.Store;

/// <summary>Les deux produits Store (mêmes produits, identité inchangée : PHASE9 §9).</summary>
internal enum StoreProduct
{
    /// <summary>Application WinUI 3 (<c>OthmanAMOR.55979B0A02F44</c>).</summary>
    App,

    /// <summary>Extension Command Palette (<c>OthmanAMOR.xRate-CommandPaletteExtension</c>).</summary>
    Ext,
}

/// <summary>Données fixes de chaque produit : dossier sous <c>docs/store</c>, nom réservé dans Partner Center.</summary>
internal static class StoreProducts
{
    public static readonly IReadOnlyList<StoreProduct> All = [StoreProduct.App, StoreProduct.Ext];

    /// <summary>Dossier du produit dans <c>docs/store/listings</c> et <c>docs/store/screenshots</c>.</summary>
    public static string Folder(this StoreProduct product) => product switch
    {
        StoreProduct.App => "app",
        StoreProduct.Ext => "ext",
        _ => throw new ArgumentOutOfRangeException(nameof(product)),
    };

    /// <summary>Nom réservé le 30/11/2026 (TASKS 9.4) : la section « Title » doit l'égaler exactement.</summary>
    public static string ReservedName(this StoreProduct product) => product switch
    {
        StoreProduct.App => "xRate: Currency Converter",
        StoreProduct.Ext => "xRate for Command Palette",
        _ => throw new ArgumentOutOfRangeException(nameof(product)),
    };
}
