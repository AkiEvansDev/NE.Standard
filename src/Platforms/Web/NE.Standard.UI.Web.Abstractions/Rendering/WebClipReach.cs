namespace NE.Standard.UI.Web.Abstractions.Rendering;

/// <summary>
/// How far an unframed component's interactive chrome protrudes past its own layout box into an enclosing clipping panel.
/// </summary>
public enum WebClipReach
{
    /// <summary>No interactive chrome protrudes past the component's box.</summary>
    None = 0,

    /// <summary>Focus contours, hover washes or negative-margin pills reach up to the contour margin.</summary>
    Contour = 1,

    /// <summary>A quiet icon button or header action hangs past the edge by its glyph inset.</summary>
    Glyph = 2
}
