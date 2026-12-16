using System.Collections.Generic;

namespace NE.Standard.UI.Web.Abstractions.Theming;

/// <summary>
/// Exposes the target icon names configured through <c>MapUIGlyph</c> so an icon pack subsetting its font at startup includes
/// framework glyphs redirected onto the pack even when they were not separately passed to the pack's registration.
/// </summary>
public interface IWebMappedGlyphs
{
    /// <summary>Gets all target icon names mapped from framework glyphs.</summary>
    IReadOnlyCollection<string> MappedIcons { get; }
}
