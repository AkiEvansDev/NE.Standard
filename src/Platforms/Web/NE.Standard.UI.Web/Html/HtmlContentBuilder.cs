using System;
using System.Collections.Generic;
using System.IO;
using NE.Standard.UI.Web.Abstractions.Html;

namespace NE.Standard.UI.Web.Html;

public sealed class HtmlContentBuilder : HtmlChildrenBuilder, IHtmlContent
{
    internal const string MaterialGlyphPrefix = "ui-icon-glyph--ms-";
    internal const string IconGlyphPrefix = "ui-icon-glyph--";

    internal const byte HasMaterialGlyph = 1;
    internal const byte HasAnyIconGlyph = 2;
    internal const byte HasUnscannedContent = 4;

    [ThreadStatic]
    private static HtmlContentBuilder? _currentRoot;

    private List<HtmlContentBuilder>? _nestedBuilders;
    private byte _markerFlags;

    internal static void NoteEmittedClass(string value)
    {
        if (_currentRoot is not { } root || !value.Contains(IconGlyphPrefix, StringComparison.Ordinal))
            return;

        root._markerFlags |= HasAnyIconGlyph;

        if (value.Contains(MaterialGlyphPrefix, StringComparison.Ordinal))
            root._markerFlags |= HasMaterialGlyph;
    }

    internal static void NoteUnscannedContent(IHtmlContent? nested = null)
    {
        if (_currentRoot is not { } root)
            return;

        if (nested is HtmlContentBuilder nestedBuilder)
        {
            if (!ReferenceEquals(nestedBuilder, root))
                (root._nestedBuilders ??= []).Add(nestedBuilder);
        }
        else
        {
            root._markerFlags |= HasUnscannedContent;
        }
    }

    internal void BeginRootScope(out HtmlContentBuilder? previous)
    {
        previous = _currentRoot;
        _currentRoot = this;
    }

    internal static void EndRootScope(HtmlContentBuilder? previous)
        => _currentRoot = previous;

    internal bool DrawsMarker(string marker)
    {
        var flags = GetEffectiveMarkerFlags();

        if ((flags & HasUnscannedContent) == 0)
        {
            if (string.Equals(marker, MaterialGlyphPrefix, StringComparison.Ordinal))
                return (flags & HasMaterialGlyph) != 0;

            if (marker.StartsWith(IconGlyphPrefix, StringComparison.Ordinal) && (flags & HasAnyIconGlyph) == 0)
                return false;
        }

        return ChildrenContainMarkupOrClass(marker);
    }

    private byte GetEffectiveMarkerFlags()
    {
        var flags = _markerFlags;

        if (_nestedBuilders is { Count: > 0 } nested)
        {
            for (var i = 0; i < nested.Count; i++)
                flags |= nested[i].GetEffectiveMarkerFlags();
        }

        return flags;
    }

    public void WriteTo(TextWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);

        WriteChildren(writer);
    }
}
