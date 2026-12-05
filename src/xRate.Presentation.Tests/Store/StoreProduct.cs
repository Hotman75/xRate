namespace xRate.Presentation.Tests.Store;

/// <summary>The two Store products (same products, identity unchanged).</summary>
internal enum StoreProduct
{
    /// <summary>Application WinUI 3 (<c>OthmanAMOR.55979B0A02F44</c>).</summary>
    App,

    /// <summary>Extension Command Palette (<c>OthmanAMOR.xRate-CommandPaletteExtension</c>).</summary>
    Ext,
}

/// <summary>Fixed data of each product: folder under <c>store</c>, name reserved in Partner Center.</summary>
internal static class StoreProducts
{
    public static readonly IReadOnlyList<StoreProduct> All = [StoreProduct.App, StoreProduct.Ext];

    /// <summary>Product folder in <c>listings</c> and <c>screenshots</c>.</summary>
    public static string Folder(this StoreProduct product) => product switch
    {
        StoreProduct.App => "app",
        StoreProduct.Ext => "ext",
        _ => throw new ArgumentOutOfRangeException(nameof(product)),
    };

    /// <summary>Name reserved on 2026-11-30: the "Title" section must equal it exactly.</summary>
    public static string ReservedName(this StoreProduct product) => product switch
    {
        StoreProduct.App => "xRate: Currency Converter",
        StoreProduct.Ext => "xRate: Currency Converter for Command Palette",
        _ => throw new ArgumentOutOfRangeException(nameof(product)),
    };
}
