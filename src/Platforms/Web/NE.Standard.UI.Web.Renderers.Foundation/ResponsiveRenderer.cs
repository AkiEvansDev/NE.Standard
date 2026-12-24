using System;
using System.Collections.Concurrent;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Html;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;

namespace NE.Standard.UI.Web.Renderers.Foundation;

/// <summary>Renders a <see cref="UIResponsive{T}"/> property as one CSS custom property per breakpoint tier that is set.</summary>
public static class ResponsiveRenderer
{
    private static readonly WebDomOperation[] MarginOperations =
    [
        .. TierOperations(WebResponsiveCss.MarginVariable, WebDomConverters.ResponsiveThicknessCss),
        .. TierOperations(WebResponsiveCss.MarginAcrossVariable, WebDomConverters.ResponsiveThicknessHorizontalCss),
        .. TierOperations(WebResponsiveCss.MarginDownVariable, WebDomConverters.ResponsiveThicknessVerticalCss)
    ];

    public static void ApplyResponsiveLayoutLength(WebRenderContext context, IHtmlElementBuilder target, UIProperty property, string cssVariableName)
    {
        ArgumentNullException.ThrowIfNull(context);
        ApplyResponsiveLayoutLength(context, target, context.Node.TypeKey, property, cssVariableName);
    }

    public static void ApplyResponsiveLayoutLength(WebRenderContext context, IHtmlElementBuilder target, string propertyOwnerTypeKey, UIProperty property, string cssVariableName)
        => ApplyResponsive<UILayoutLength>(context, target, propertyOwnerTypeKey, property, cssVariableName, WebCssValues.ResponsiveLayoutLength, WebDomConverters.ResponsiveLayoutLengthCss);

    /// <summary>
    /// A component's own width or height: as <see cref="ApplyResponsiveLayoutLength(WebRenderContext, IHtmlElementBuilder, string, UIProperty, string)"/>,
    /// but <c>Fill</c> takes the parent's room less the component's margins on <paramref name="axis"/> (<see cref="ApplyResponsiveMargin"/>).
    /// </summary>
    public static void ApplyResponsiveSize(WebRenderContext context, IHtmlElementBuilder target, string propertyOwnerTypeKey, UIProperty property, string cssVariableName, UIOrientation axis)
        => ApplyResponsiveSize(context, target, propertyOwnerTypeKey, property, cssVariableName, axis, after: null);

    /// <summary>As <see cref="ApplyResponsiveSize(WebRenderContext, IHtmlElementBuilder, string, UIProperty, string, UIOrientation)"/>, a patch running <paramref name="after"/> once the tiers are written.</summary>
    internal static void ApplyResponsiveSize(WebRenderContext context, IHtmlElementBuilder target, string propertyOwnerTypeKey, UIProperty property, string cssVariableName, UIOrientation axis, WebDomOperation? after)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentException.ThrowIfNullOrWhiteSpace(cssVariableName);

        WebResponsiveConverters converters = cssVariableName is WebResponsiveCss.WidthVariable or WebResponsiveCss.HeightVariable
            ? (axis == UIOrientation.Horizontal ? WebDomConverters.ResponsiveWidthCss : WebDomConverters.ResponsiveHeightCss)
            : (axis == UIOrientation.Horizontal ? WebDomConverters.ResponsiveWidthBoundCss : WebDomConverters.ResponsiveHeightBoundCss);

        ResponsiveSizeProperty responsive = ResponsiveSizeProperty.ByVariable.GetOrAdd((cssVariableName, axis, converters, after), static key =>
        {
            WebDomOperation[] tiers = TierOperations(key.Variable, key.Converters);

            return new ResponsiveSizeProperty(key.Variable, key.Axis, key.After is null ? tiers : [.. tiers, key.After]);
        });

        _ = WebComponentRendererBase.RenderProperty(context, target, propertyOwnerTypeKey, property, responsive.Write, responsive.Operations);
    }

    /// <summary>
    /// A component's margin as <c>--ui-margin</c>'s tiers, beside each tier's sides summed across and down, which is what a <c>Fill</c>
    /// size leaves out (<see cref="ApplyResponsiveSize(WebRenderContext, IHtmlElementBuilder, string, UIProperty, string, UIOrientation)"/>).
    /// </summary>
    public static void ApplyResponsiveMargin(WebRenderContext context, IHtmlElementBuilder target, string propertyOwnerTypeKey, UIProperty property)
        => _ = WebComponentRendererBase.RenderProperty<UIResponsive<UIThickness>?>(context, target, propertyOwnerTypeKey, property, static (element, value) =>
        {
            if (value is UIResponsive<UIThickness> margin)
                WebResponsiveCss.WriteMargin(element, margin);
        }, MarginOperations);

    public static void ApplyResponsiveThickness(WebRenderContext context, IHtmlElementBuilder target, UIProperty property, string cssVariableName)
    {
        ArgumentNullException.ThrowIfNull(context);
        ApplyResponsiveThickness(context, target, context.Node.TypeKey, property, cssVariableName);
    }

    public static void ApplyResponsiveThickness(WebRenderContext context, IHtmlElementBuilder target, string propertyOwnerTypeKey, UIProperty property, string cssVariableName)
        => ApplyResponsive<UIThickness>(context, target, propertyOwnerTypeKey, property, cssVariableName, WebCssValues.Thickness, WebDomConverters.ResponsiveThicknessCss);

    /// <summary>
    /// A padding's tiers (<see cref="WebCssValues.Padding"/>), each side at least the overlay bar's room where the box keeps it, written on
    /// the box that keeps it, which a patch finds by <paramref name="part"/> where it is not the root: the room they name is read where they
    /// are written.
    /// </summary>
    public static void ApplyResponsivePadding(WebRenderContext context, IHtmlElementBuilder target, UIProperty property, string cssVariableName, string? part = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        ApplyResponsive<UIThickness>(context, target, context.Node.TypeKey, property, cssVariableName, WebCssValues.Padding, WebDomConverters.ResponsivePaddingCss, part: part);
    }

    public static void ApplyResponsiveRadius(WebRenderContext context, IHtmlElementBuilder target, UIProperty property, string cssVariableName)
    {
        ArgumentNullException.ThrowIfNull(context);
        ApplyResponsiveRadius(context, target, context.Node.TypeKey, property, cssVariableName);
    }

    public static void ApplyResponsiveRadius(WebRenderContext context, IHtmlElementBuilder target, string propertyOwnerTypeKey, UIProperty property, string cssVariableName)
        => ApplyResponsive<UICornerRadius>(context, target, propertyOwnerTypeKey, property, cssVariableName, WebCssValues.Radius, WebDomConverters.ResponsiveRadiusCss);

    public static void ApplyResponsiveAspectRatio(WebRenderContext context, IHtmlElementBuilder target, UIProperty property, string cssVariableName = WebResponsiveCss.AspectRatioVariable)
    {
        ArgumentNullException.ThrowIfNull(context);
        ApplyResponsiveAspectRatio(context, target, context.Node.TypeKey, property, cssVariableName);
    }

    public static void ApplyResponsiveAspectRatio(WebRenderContext context, IHtmlElementBuilder target, string propertyOwnerTypeKey, UIProperty property, string cssVariableName)
        => ApplyResponsive<UIAspectRatio>(context, target, propertyOwnerTypeKey, property, cssVariableName, WebCssValues.ResponsiveAspectRatio, WebDomConverters.ResponsiveAspectRatioCss, writer: WriteAspectRatio);

    private static void WriteAspectRatio(IHtmlElementBuilder target, UIResponsive<UIAspectRatio> ratio, string cssVariableName)
        => WebResponsiveCss.WriteAspectRatio(target, ratio, cssVariableName);

    public static void ApplyResponsiveSpacing(WebRenderContext context, IHtmlElementBuilder target, UIProperty property, string cssVariableName)
    {
        ArgumentNullException.ThrowIfNull(context);
        ApplyResponsiveSpacing(context, target, context.Node.TypeKey, property, cssVariableName);
    }

    public static void ApplyResponsiveSpacing(WebRenderContext context, IHtmlElementBuilder target, UIProperty property, string cssVariableName, string? part)
    {
        ArgumentNullException.ThrowIfNull(context);
        ApplyResponsive<double>(context, target, context.Node.TypeKey, property, cssVariableName, WebCssValues.Pixels, WebDomConverters.ResponsivePixelsCss, part: part);
    }

    public static void ApplyResponsiveSpacing(WebRenderContext context, IHtmlElementBuilder target, string propertyOwnerTypeKey, UIProperty property, string cssVariableName)
        => ApplyResponsive<double>(context, target, propertyOwnerTypeKey, property, cssVariableName, WebCssValues.Pixels, WebDomConverters.ResponsivePixelsCss);

    private static void ApplyResponsive<T>(WebRenderContext context, IHtmlElementBuilder target, string propertyOwnerTypeKey, UIProperty property, string cssVariableName, Func<T, string> formatter, WebResponsiveConverters converters, WebDomOperation? after = null, string? part = null, Action<IHtmlElementBuilder, UIResponsive<T>, string>? writer = null)
        where T : struct
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentException.ThrowIfNullOrWhiteSpace(cssVariableName);
        ArgumentNullException.ThrowIfNull(formatter);

        // Built once per variable, its converters, what runs after and the part it is written on, since a size and a plain length may
        // share a name: every component renders its sizes and padding through here.
        ResponsiveProperty<T> responsive = ResponsiveProperty<T>.ByVariable.GetOrAdd((cssVariableName, converters, after, part, writer), static (key, formatter) =>
        {
            WebDomOperation[] tiers = TierOperations(key.Variable, key.Converters, (name, _, converter) => WebDomOperation.Style(name, key.Part, converter));

            return new ResponsiveProperty<T>(key.Variable, formatter, key.After is null ? tiers : [.. tiers, key.After], key.Writer);
        }, formatter);

        _ = WebComponentRendererBase.RenderProperty(context, target, propertyOwnerTypeKey, property, responsive.Write, responsive.Operations);
    }

    /// <summary>The patch operations of one responsive value: a custom property per tier, each through its tier's converter.</summary>
    public static WebDomOperation[] TierOperations(string cssVariableName, WebResponsiveConverters converters)
        => TierOperations(cssVariableName, converters, static (name, target, converter) => WebDomOperation.Style(name, target, converter));

    /// <summary>As <see cref="TierOperations(string, WebResponsiveConverters)"/>, targeting <paramref name="target"/> and marked <paramref name="optional"/> when needed.</summary>
    public static WebDomOperation[] TierOperations(string cssVariableName, WebResponsiveConverters converters, string? target, bool optional)
        => TierOperations(cssVariableName, converters, (name, _, converter) => WebDomOperation.Style(name, target, converter, optional));

    /// <summary>As <see cref="TierOperations(string, WebResponsiveConverters)"/>, but each tier through <paramref name="operation"/>: an attribute per tier.</summary>
    internal static WebDomOperation[] TierOperations(string name, WebResponsiveConverters converters, Func<string, string?, string?, WebDomOperation> operation)
    {
        ArgumentNullException.ThrowIfNull(converters);

        WebDomOperation[] operations = new WebDomOperation[converters.Names.Count];

        for (UIResponsiveTier tier = UIResponsiveTier.Base; tier <= UIResponsiveTier.Xxl; tier++)
            operations[(int)tier] = operation(WebResponsiveCss.TierName(name, tier), null, converters[tier]);

        return operations;
    }

    /// <summary>One responsive custom property's operations and its static write, shared by every component rendering it.</summary>
    private sealed class ResponsiveProperty<T>(string cssVariableName, Func<T, string> formatter, WebDomOperation[] operations, Action<IHtmlElementBuilder, UIResponsive<T>, string>? writer)
        where T : struct
    {
        public static readonly ConcurrentDictionary<(string Variable, WebResponsiveConverters Converters, WebDomOperation? After, string? Part, Action<IHtmlElementBuilder, UIResponsive<T>, string>? Writer), ResponsiveProperty<T>> ByVariable = new();

        public WebDomOperation[] Operations { get; } = operations;

        public Action<IHtmlElementBuilder, UIResponsive<T>?> Write { get; } = (target, value) =>
        {
            if (value is UIResponsive<T> responsive)
            {
                if (writer is not null)
                    writer(target, responsive, cssVariableName);
                else
                    WebResponsiveCss.WriteTiers(target, responsive, cssVariableName, formatter);
            }
        };
    }

    private sealed class ResponsiveSizeProperty(string cssVariableName, UIOrientation axis, WebDomOperation[] operations)
    {
        public static readonly ConcurrentDictionary<(string Variable, UIOrientation Axis, WebResponsiveConverters Converters, WebDomOperation? After), ResponsiveSizeProperty> ByVariable = new();

        public WebDomOperation[] Operations { get; } = operations;

        public Action<IHtmlElementBuilder, UIResponsive<UILayoutLength>?> Write { get; } = (target, value) =>
        {
            if (value is UIResponsive<UILayoutLength> responsive)
                WebResponsiveCss.WriteSize(target, responsive, cssVariableName, axis);
        };
    }
}
