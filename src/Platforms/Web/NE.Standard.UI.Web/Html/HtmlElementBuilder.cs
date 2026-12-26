using System;
using System.Buffers;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using NE.Standard.UI.Web.Abstractions.Html;
using NE.Standard.UI.Web.Abstractions.Rendering;

namespace NE.Standard.UI.Web.Html;

internal sealed class HtmlElementBuilder : HtmlChildrenBuilder, IHtmlElementBuilder, IHtmlContent
{
    private static readonly FrozenSet<string> VoidElements = new[]
    {
        "area",
        "base",
        "br",
        "col",
        "embed",
        "hr",
        "img",
        "input",
        "link",
        "meta",
        "source",
        "track",
        "wbr"
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    // What a style may hold only inside a quoted string: outside one each ends the declaration, opens a block or starts an escape,
    // and a raw control character ends the string itself. `*` for a comment's start, `/*`: it would hide what follows, the next
    // declaration's end among it, so a later value's quoted text would stand outside any string.
    private static readonly SearchValues<char> StyleDelimiters = SearchValues.Create(StyleDelimiterCharacters());

    private const char NoQuote = '\0';

    // Made on first use: most elements carry no inline style and many no class or attribute, and a page is tens of thousands of elements.
    private List<KeyValuePair<string, string?>>? _attributes;
    private List<string>? _classes;
    private List<KeyValuePair<string, string>>? _styles;

    public HtmlElementBuilder(string tag)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tag);
        Tag = tag;
    }

    public string Tag { get; }

    internal bool ContainsMarkupOrClass(string token)
    {
        if (_classes is { Count: > 0 } classes)
        {
            for (var i = 0; i < classes.Count; i++)
            {
                if (classes[i].Contains(token, StringComparison.Ordinal))
                    return true;
            }
        }

        return ChildrenContainMarkupOrClass(token);
    }

    /// <summary>
    /// Adds a class, ignoring one the element already carries, since a repeat would print the class twice; an empty one — what a
    /// class switch answers for a value it does not know — adds nothing rather than failing the page.
    /// </summary>
    public IHtmlElementBuilder Class(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return this;

        _classes ??= [];

        // List<string>.Contains is ordinal already; the comparer overload would enumerate through an allocated enumerator.
        if (!_classes.Contains(value))
        {
            _classes.Add(value);
            HtmlContentBuilder.NoteEmittedClass(value);
        }

        return this;
    }

    /// <summary>
    /// Adds an attribute, replacing one of the same name — the last write wins, since a repeated attribute would be invalid HTML.
    /// </summary>
    public IHtmlElementBuilder Attribute(string name, string? value = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        List<KeyValuePair<string, string?>> attributes = _attributes ??= [];

        for (var i = 0; i < attributes.Count; i++)
        {
            if (string.Equals(attributes[i].Key, name, StringComparison.OrdinalIgnoreCase))
            {
                attributes[i] = new KeyValuePair<string, string?>(name, value);

                return this;
            }
        }

        attributes.Add(new KeyValuePair<string, string?>(name, value));

        return this;
    }

    /// <summary>
    /// Adds an inline style; a value that formats to nothing is left out, so the stylesheet's own applies, rather than failing the page —
    /// and so is one that would end its declaration (a <c>;</c>, a brace, a backslash or a comment's start outside a quoted string, an
    /// unclosed string).
    /// </summary>
    /// <remarks>HTML encoding keeps a value inside the attribute; only this keeps a bound string from adding declarations of its own.</remarks>
    public IHtmlElementBuilder Style(string name, string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if (name.AsSpan().IndexOfAny(StyleDelimiters) >= 0 || name.Contains(':', StringComparison.Ordinal))
            throw new ArgumentException($"Style property name '{name}' holds a character no property name has.", nameof(name));

        if (string.IsNullOrWhiteSpace(value) || !IsOneDeclarationValue(value))
            return this;

        (_styles ??= []).Add(new KeyValuePair<string, string>(name, value));
        SyncStyleHooks(name, value);

        return this;
    }

    /// <summary>
    /// Whether a value stays one declaration's: every delimiter inside a closed quoted string, as <c>WebCssValues.CssString</c> writes one.
    /// </summary>
    internal static bool IsOneDeclarationValue(ReadOnlySpan<char> value)
    {
        // The common case, a number or a variable, holds none at all.
        if (value.IndexOfAny(StyleDelimiters) < 0)
            return true;

        var quote = NoQuote;

        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];

            if (char.IsControl(c))
                return false;

            if (quote != NoQuote)
            {
                if (c == '\\')
                {
                    // An escape takes the next character, which a string cannot end on.
                    if (++i >= value.Length || char.IsControl(value[i]))
                        return false;
                }
                else if (c == quote)
                {
                    quote = NoQuote;
                }

                continue;
            }

            if (c is '"' or '\'')
                quote = c;
            else if (c is ';' or '{' or '}' or '\\' || (c == '/' && i + 1 < value.Length && value[i + 1] == '*'))
                return false;
        }

        return quote == NoQuote;
    }

    private static readonly string[] ResponsiveSuffixes = ["", "-sm", "-md", "-xl", "-xxl"];
    private static readonly string[] ResponsiveTierNames = ["base", "sm", "md", "xl", "xxl"];

    private void SyncStyleHooks(string name, string value)
    {
        if (string.Equals(name, "color", StringComparison.Ordinal))
        {
            _ = Attribute(WebAttributes.HasColor);
            return;
        }

        if (!name.StartsWith("--ui-", StringComparison.Ordinal))
            return;

        if (TryStripTierSuffix(name.AsSpan(), out ReadOnlySpan<char> baseName))
            _ = Attribute(WebAttributes.Responsive);

        switch (baseName)
        {
            case "--ui-border-thickness":
                _ = Attribute(WebAttributes.HasBorder);
                break;
            case "--ui-border-radius":
                _ = Attribute(WebAttributes.HasRadius);
                RefreshRadiusShapeAttribute();
                break;
            case "--ui-align-h":
                RefreshAlignmentAttribute("--ui-align-h", WebAttributes.AlignH, centerBaseOnly: true);
                break;
            case "--ui-align-v":
                RefreshAlignmentAttribute("--ui-align-v", WebAttributes.AlignV, centerBaseOnly: false);
                break;
            case "--ui-surface-color":
                _ = Attribute(WebAttributes.HasSurfaceColor);
                break;
            case "--ui-height":
                _ = Attribute(WebAttributes.HasHeight);

                if (string.Equals(name, "--ui-height", StringComparison.Ordinal))
                {
                    if (value.StartsWith("var(--ui-fill-height", StringComparison.Ordinal))
                        _ = Attribute(WebAttributes.HeightFill);
                    else
                        RemoveAttribute(WebAttributes.HeightFill);
                }

                break;
            case "--ui-max-height":
                _ = Attribute(WebAttributes.HasMaxHeight);
                break;
            case "--ui-padding":
                _ = Attribute(WebAttributes.HasPadding);
                break;
            case "--ui-aspect-ratio":
                _ = Attribute(WebAttributes.HasAspect);
                break;
            case "--ui-scrollbar-air":
                _ = Attribute(WebAttributes.ScrollbarAir);
                break;
            case "--ui-container-spacing":
                _ = Attribute(WebAttributes.HasContainerSpacing);
                break;
            case "--ui-items-view-padding":
                _ = Attribute(WebAttributes.HasItemsPadding);
                break;
            case "--ui-slider-row-box":
                _ = Attribute(WebAttributes.HasRowBox);
                break;
            case "--ui-selected-mark":
                if (SelectionMarkToken(value) is string markToken)
                    _ = Attribute(WebAttributes.SelectedMark, markToken);
                else
                    RemoveAttribute(WebAttributes.SelectedMark);

                break;
            default:
                break;
        }
    }

    private static bool TryStripTierSuffix(ReadOnlySpan<char> name, out ReadOnlySpan<char> baseName)
    {
        if (name.EndsWith("-sm", StringComparison.Ordinal) || name.EndsWith("-md", StringComparison.Ordinal) || name.EndsWith("-xl", StringComparison.Ordinal))
        {
            baseName = name[..^3];
            return true;
        }

        if (name.EndsWith("-xxl", StringComparison.Ordinal))
        {
            baseName = name[..^4];
            return true;
        }

        baseName = name;
        return false;
    }

    private void RefreshRadiusShapeAttribute()
    {
        var hasPill = false;

        for (var i = 0; i < ResponsiveSuffixes.Length; i++)
        {
            if (TryGetStyleValue("--ui-border-radius" + ResponsiveSuffixes[i], out var tierValue) && tierValue.Contains("999px", StringComparison.Ordinal))
            {
                hasPill = true;
                break;
            }
        }

        if (!hasPill)
        {
            RemoveAttribute(WebAttributes.RadiusShape);
            return;
        }

        StringBuilder builder = new();

        if (TryGetStyleValue("--ui-border-radius", out var baseValue) && baseValue.Contains("999px", StringComparison.Ordinal))
            _ = builder.Append("pill");

        for (var i = 1; i < ResponsiveSuffixes.Length; i++)
        {
            if (!TryGetStyleValue("--ui-border-radius" + ResponsiveSuffixes[i], out var tierValue))
                continue;

            if (builder.Length > 0)
                _ = builder.Append(' ');

            _ = builder.Append(ResponsiveTierNames[i]).Append(tierValue.Contains("999px", StringComparison.Ordinal) ? "-pill" : "-box");
        }

        if (builder.Length > 0)
            _ = Attribute(WebAttributes.RadiusShape, builder.ToString());
        else
            RemoveAttribute(WebAttributes.RadiusShape);
    }

    private void RefreshAlignmentAttribute(string baseVariable, string attributeName, bool centerBaseOnly)
    {
        // Horizontal alignment's stylesheet hooks read only base `center` and breakpoint tiers (`runtime.less`), while vertical alignment also reads base `stretch`.
        StringBuilder? builder = null;

        if (TryGetStyleValue(baseVariable, out var baseValue) && (!centerBaseOnly || string.Equals(baseValue, "center", StringComparison.Ordinal)))
        {
            builder = new StringBuilder();
            _ = builder.Append(baseValue);
        }

        for (var i = 1; i < ResponsiveSuffixes.Length; i++)
        {
            if (!TryGetStyleValue(baseVariable + ResponsiveSuffixes[i], out var tierValue))
                continue;

            builder ??= new StringBuilder();

            if (builder.Length > 0)
                _ = builder.Append(' ');

            var tier = ResponsiveTierNames[i];
            _ = builder.Append(tier).Append(' ').Append(tier).Append('-').Append(tierValue);
        }

        if (builder is { Length: > 0 })
            _ = Attribute(attributeName, builder.ToString());
        else
            RemoveAttribute(attributeName);
    }

    private bool TryGetStyleValue(string name, out string value)
    {
        if (_styles is { Count: > 0 } styles)
        {
            for (var i = styles.Count - 1; i >= 0; i--)
            {
                if (string.Equals(styles[i].Key, name, StringComparison.Ordinal))
                {
                    value = styles[i].Value;
                    return value.Length > 0;
                }
            }
        }

        value = string.Empty;
        return false;
    }

    private static string? SelectionMarkToken(string value)
    {
        if (string.Equals(value, "none", StringComparison.Ordinal))
            return "none";

        if (value.StartsWith("inset 2px", StringComparison.Ordinal))
            return "left";

        if (value.StartsWith("inset -2px", StringComparison.Ordinal))
            return "right";

        if (value.StartsWith("inset 0 2px", StringComparison.Ordinal))
            return "top";

        if (value.StartsWith("inset 0 -2px", StringComparison.Ordinal))
            return "bottom";

        return null;
    }

    private void RemoveAttribute(string name)
    {
        if (_attributes is not { Count: > 0 } attributes)
            return;

        for (var i = attributes.Count - 1; i >= 0; i--)
        {
            if (string.Equals(attributes[i].Key, name, StringComparison.OrdinalIgnoreCase))
                attributes.RemoveAt(i);
        }
    }

    private static string StyleDelimiterCharacters()
    {
        var characters = new char[32 + 8];

        for (var i = 0; i < 32; i++)
            characters[i] = (char)i;

        ";{}\\\"'*".CopyTo(characters.AsSpan(32));
        characters[^1] = '\u007F';

        return new string(characters);
    }

    public void WriteTo(TextWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);

        writer.Write('<');
        writer.Write(Tag);

        if (_classes is { Count: > 0 } classes)
            WriteClassAttribute(writer, classes);

        if (_attributes is { Count: > 0 } attributes)
        {
            for (var i = 0; i < attributes.Count; i++)
            {
                KeyValuePair<string, string?> attribute = attributes[i];
                WriteAttribute(writer, attribute.Key, attribute.Value);
            }
        }

        if (_styles is { Count: > 0 } styles)
            WriteStyleAttribute(writer, styles);

        if (VoidElements.Contains(Tag))
        {
            writer.Write('>');
            return;
        }

        writer.Write('>');

        WriteChildren(writer);

        writer.Write("</");
        writer.Write(Tag);
        writer.Write('>');
    }

    // Encoded straight into the writer: the string-returning overload allocates a copy of every value that needs escaping.
    private static void WriteClassAttribute(TextWriter writer, List<string> classes)
    {
        writer.Write(" class=\"");

        for (var i = 0; i < classes.Count; i++)
        {
            if (i > 0)
                writer.Write(' ');

            WebUtility.HtmlEncode(classes[i], writer);
        }

        writer.Write('"');
    }

    private static void WriteAttribute(TextWriter writer, string name, string? value)
    {
        writer.Write(' ');
        writer.Write(name);

        if (value is null)
            return;

        writer.Write("=\"");
        WebUtility.HtmlEncode(value, writer);
        writer.Write('"');
    }

    private static void WriteStyleAttribute(TextWriter writer, List<KeyValuePair<string, string>> styles)
    {
        writer.Write(" style=\"");

        for (var i = 0; i < styles.Count; i++)
        {
            if (i > 0)
                writer.Write("; ");

            KeyValuePair<string, string> style = styles[i];

            WebUtility.HtmlEncode(style.Key, writer);
            writer.Write(": ");
            WebUtility.HtmlEncode(style.Value, writer);
        }

        writer.Write('"');
    }
}
