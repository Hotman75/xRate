namespace xRate.Presentation.Palette;

/// <summary>Role of a palette row (drives icon, style and tests; the extension maps it to a <c>ListItem</c>).</summary>
public enum PaletteRowKind
{
    /// <summary>Home row: how to type a query.</summary>
    Hint,

    /// <summary>Converted total.</summary>
    Result,

    /// <summary>Rate of the pair.</summary>
    Rate,

    /// <summary>One term of a multi-term query.</summary>
    Term,

    /// <summary>Favorites page: amount in the source currency.</summary>
    Source,

    /// <summary>Favorites page: one favorite currency.</summary>
    Favorite,

    /// <summary>Catalog: one currency.</summary>
    Currency,

    /// <summary>Catalog header ("Code" / "Name · Symbol").</summary>
    Header,

    /// <summary>Information row (pending conversion, empty favorites…).</summary>
    Info,

    /// <summary>Error row.</summary>
    Error
}
