using System;

namespace xRate.App.Flags;

/// <summary>Resolved flag of a currency code.</summary>
/// <param name="Kind">Vector file, PNG or drawn token.</param>
/// <param name="Uri">ms-appx URI of the file (null for a token).</param>
/// <param name="TokenKind">Look of the token (only meaningful when <paramref name="Kind"/> is <see cref="FlagAssetKind.Token"/>).</param>
/// <param name="TokenLabel">Short label drawn on the token ("Au", "₿", "SOL"); empty for files.</param>
public sealed record FlagAsset(FlagAssetKind Kind, Uri? Uri, FlagTokenKind TokenKind, string TokenLabel);
