namespace NE.Standard.UI.Primitives.Styling;

/// <summary>
/// Defines how a badge spends its colour: on its ground, on a light tint of it, on its edge alone, or on a leading dot in a neutral frame.
/// </summary>
public enum UIBadgeFill
{
    /// <summary>
    /// The colour as the ground, with the words in the colour that reads on it.
    /// </summary>
    Filled = 0,

    /// <summary>
    /// A light tint of the colour as the ground, with the words in the colour's ink.
    /// </summary>
    Tinted = 1,

    /// <summary>
    /// No ground, a thin edge in the colour, and the words in the colour's ink.
    /// </summary>
    Outline = 2,

    /// <summary>
    /// A neutral surface frame with a leading dot in the badge's colour before the words.
    /// </summary>
    Dot = 3,
}
