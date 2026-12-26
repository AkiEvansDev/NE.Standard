using System;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Html;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using NE.Standard.UI.Web.Renderers.Foundation;
using NE.Standard.UI.Web.Renderers.Layouts;

namespace NE.Standard.UI.Web.Renderers.Contents;

/// <summary>
/// A picture in a box of its own: the box takes the size, shape and corners, the picture fills it, and one with no picture shows its
/// fallback glyph over the box (<c>image-fallback-engine.ts</c>), which an <c>&lt;img&gt;</c> alone could not hold.
/// </summary>
public sealed class ImageComponentRenderer : WebComponentRendererBase
{
    private static readonly WebDomOperation[] SourceOperations = [WebDomOperation.Attribute("src", converter: WebDomConverters.SafeImageSource)];
    private static readonly WebDomOperation[] FallbackSourceOperations = [WebDomOperation.Attribute(WebAttributes.FallbackSrc, converter: WebDomConverters.SafeImageSource)];
    private static readonly WebDomOperation[] AltTextOperations = [WebDomOperation.Attribute("alt", converter: WebDomConverters.EmptyText, convertsNull: true)];
    private static readonly WebDomOperation[] LazyOperations = [WebDomOperation.ToggleAttribute("loading", condition: WebValueCondition.IsTrue, value: "lazy")];
    private static readonly WebDomOperation[] FitOperations = [WebDomOperation.Class(converter: WebDomConverters.ImageFitClass)];
    private static readonly WebDomOperation[] ShapeOperations = [WebDomOperation.Class(converter: WebDomConverters.ImageShapeClass)];
    private static readonly WebDomOperation[] IconFallbackOperations = [WebDomOperation.Attribute(WebAttributes.IconFallback, converter: WebDomConverters.DrawnIcon)];

    public override string ComponentTypeKey => ImageComponent.ComponentTypeKey;

    protected override string ElementName => "span";

    protected override string ClassName => WebClassNames.Image;

    /// <summary>An anchor where the image links to an address (<see cref="ILinkableComponent.Url"/>), as a surface or file tile is.</summary>
    protected override (string ElementName, string ClassName) ResolveRoot(WebRenderContext context)
        => DrawsLink(context) ? ("a", ClassName) : base.ResolveRoot(context);

    protected override void RenderComponent(WebRenderContext context, IHtmlElementBuilder root)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);

        SurfaceRendererBase.RenderClickable(context, root);

        if (DrawsLink(context))
            RenderLinkAddress(context, root, ILinkableComponent.UrlProperty);

        RenderAccessibleName(context, root);

        _ = RenderProperty<UIImageFit?>(context, root, ImageComponent.FitProperty, static (target, value) =>
        {
            if (value is UIImageFit fit)
                _ = target.Class(WebClassNames.ImageFit(fit));
        }, FitOperations);

        // Through the border's radius chain, which the shape's circle outranks in the stylesheet.
        ResponsiveRenderer.ApplyResponsiveRadius(context, root, ImageComponent.BorderRadiusProperty, WebResponsiveCss.BorderRadiusVariable);
        ResponsiveRenderer.ApplyResponsiveAspectRatio(context, root, ImageComponent.AspectRatioProperty, WebResponsiveCss.AspectRatioVariable);

        _ = RenderProperty<UIShape?>(context, root, ImageComponent.ShapeProperty, static (target, value) =>
        {
            if (value is UIShape shape && WebClassNames.ImageShape(shape) is { Length: > 0 } className)
                _ = target.Class(className);
        }, ShapeOperations);

        RenderTooltip(context, root);

        _ = ResolveRenderValue(context, ImageComponent.IconFallbackProperty, out string? iconFallback, out _);
        _ = RenderProperty<string?>(context, root, ImageComponent.IconFallbackProperty, static (target, value) =>
        {
            if (IconValueRenderer.Draws(value))
                _ = target.Attribute(WebAttributes.IconFallback, value);
        }, IconFallbackOperations);

        _ = root.Element("img", picture => RenderPicture(context, picture));

        RenderStandIn(context, root, iconFallback);
    }

    private static void RenderPicture(WebRenderContext context, IHtmlElementBuilder picture)
    {
        _ = picture.Class(WebClassNames.ImagePicture);

        // Deferred by default so long lists fetch only pictures near the viewport; SetLazy(false) loads drawer or dialog chrome eagerly.
        _ = RenderProperty<bool?>(context, picture, ImageComponent.LazyProperty, static (target, value) =>
        {
            if (value != false)
                _ = target.Attribute("loading", "lazy");
        }, LazyOperations);
        _ = picture.Attribute("decoding", "async");

        _ = RenderProperty<string?>(context, picture, ImageComponent.SourceProperty, static (target, value) =>
        {
            if (WebUrlSafety.IsSafeImageSource(value))
                _ = target.Attribute("src", value);
        }, SourceOperations);

        _ = RenderProperty<string?>(context, picture, ImageComponent.FallbackSourceProperty, static (target, value) =>
        {
            if (WebUrlSafety.IsSafeImageSource(value))
                _ = target.Attribute(WebAttributes.FallbackSrc, value);
        }, FallbackSourceOperations);

        _ = RenderProperty<string?>(context, picture, ImageComponent.AltTextProperty, static (target, value)
            => target.Attribute("alt", value ?? string.Empty), AltTextOperations);
    }

    /// <summary>
    /// A picture with neither a source nor a fallback source shows its glyph from the first paint, the person's on a round one and a
    /// picture's on any other; one that fails later is the client's to answer.
    /// </summary>
    private static void RenderStandIn(WebRenderContext context, IHtmlElementBuilder root, string? iconFallback)
    {
        _ = ResolveRenderValue(context, ImageComponent.SourceProperty, out string? source, out _);
        _ = ResolveRenderValue(context, ImageComponent.FallbackSourceProperty, out string? fallbackSource, out _);

        if (WebUrlSafety.IsSafeImageSource(source) || WebUrlSafety.IsSafeImageSource(fallbackSource))
            return;

        _ = ResolveRenderValue(context, ImageComponent.ShapeProperty, out UIShape? shape, out _);
        _ = root.Attribute(WebAttributes.ImageFailed);
        IconValueRenderer.RenderStandInGlyph(root, iconFallback, shape == UIShape.Circle);
    }
}
