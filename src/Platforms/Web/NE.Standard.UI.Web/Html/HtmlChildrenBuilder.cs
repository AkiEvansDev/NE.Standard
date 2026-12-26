using System;
using System.Collections.Generic;
using System.IO;
using NE.Standard.UI.Web.Abstractions.Html;

namespace NE.Standard.UI.Web.Html;

/// <summary>
/// The child list a fragment and an element share: raw markup, text, nested elements and content, written in order.
/// </summary>
/// <remarks>A base rather than a list held by each: a page is tens of thousands of elements, and composition is one more object per element.</remarks>
public abstract class HtmlChildrenBuilder : IHtmlBuilder
{
    private List<IHtmlContent>? _children;

    private protected HtmlChildrenBuilder()
    {
    }

    public IHtmlBuilder Raw(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (this is HtmlContentBuilder root)
        {
            root.BeginRootScope(out HtmlContentBuilder? previous);
            try
            {
                HtmlContentBuilder.NoteUnscannedContent();
            }
            finally
            {
                HtmlContentBuilder.EndRootScope(previous);
            }
        }
        else
        {
            HtmlContentBuilder.NoteUnscannedContent();
        }

        (_children ??= []).Add(new RawHtmlContent(value));

        return this;
    }

    public IHtmlBuilder Text(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        (_children ??= []).Add(new TextHtmlContent(value));

        return this;
    }

    public IHtmlBuilder Element(string tag, Action<IHtmlElementBuilder> configure)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tag);
        ArgumentNullException.ThrowIfNull(configure);

        HtmlElementBuilder element = new(tag);

        if (this is HtmlContentBuilder root)
        {
            root.BeginRootScope(out HtmlContentBuilder? previous);
            try
            {
                configure(element);
            }
            finally
            {
                HtmlContentBuilder.EndRootScope(previous);
            }
        }
        else
        {
            configure(element);
        }

        (_children ??= []).Add(element);

        return this;
    }

    public IHtmlBuilder Content(IHtmlContent content)
    {
        ArgumentNullException.ThrowIfNull(content);

        if (this is HtmlContentBuilder root)
        {
            root.BeginRootScope(out HtmlContentBuilder? previous);
            try
            {
                HtmlContentBuilder.NoteUnscannedContent(content);
            }
            finally
            {
                HtmlContentBuilder.EndRootScope(previous);
            }
        }
        else
        {
            HtmlContentBuilder.NoteUnscannedContent(content);
        }

        (_children ??= []).Add(content);

        return this;
    }

    /// <summary>Writes the children in the order they were added.</summary>
    protected void WriteChildren(TextWriter writer)
    {
        if (_children is not { Count: > 0 } children)
            return;

        for (var i = 0; i < children.Count; i++)
            children[i].WriteTo(writer);
    }

    internal bool ChildrenContainMarkupOrClass(string token)
    {
        if (_children is not { Count: > 0 } children)
            return false;

        for (var i = 0; i < children.Count; i++)
        {
            IHtmlContent child = children[i];
            var found = child switch
            {
                HtmlElementBuilder element => element.ContainsMarkupOrClass(token),
                HtmlChildrenBuilder fragment => fragment.ChildrenContainMarkupOrClass(token),
                RawHtmlContent raw => raw.ContainsRaw(token),
                Utf8HtmlContent utf8 => utf8.ContainsAscii(token),
                _ => false
            };

            if (found)
                return true;
        }

        return false;
    }
}
