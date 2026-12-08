namespace xRate.Core.Currencies;

/// <summary>
/// Colors of a token, as 0xRRGGBB values. Metals use a radial gradient (<see cref="Highlight"/> at the center,
/// <see cref="Fill"/> at <see cref="FlagTokenTable.GradientMidOffset"/>, <see cref="Shade"/> at the edge); flat tokens
/// have the three colors equal and <see cref="IsGradient"/> false.
/// </summary>
/// <param name="Fill">Main color (flat fill, or middle stop of the gradient).</param>
/// <param name="Highlight">Lit stop of the gradient (first stop).</param>
/// <param name="Shade">Dark stop of the gradient (last stop).</param>
/// <param name="Label">Color of the label drawn on the token.</param>
/// <param name="IsGradient">True for the metals (radial gradient), false for a flat fill.</param>
public readonly record struct FlagTokenStyle(uint Fill, uint Highlight, uint Shade, uint Label, bool IsGradient);
