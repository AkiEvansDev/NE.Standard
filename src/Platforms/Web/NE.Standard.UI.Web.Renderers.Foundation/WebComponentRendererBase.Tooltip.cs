using System;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Html;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;

namespace NE.Standard.UI.Web.Renderers.Foundation;

public abstract partial class WebComponentRendererBase
{
    private static readonly WebDomOperation TooltipTitleOperation = WebDomOperation.Attribute(WebAttributes.TooltipTitle, converter: WebDomConverters.NonBlankText);
    private static readonly WebDomOperation[] TooltipTitleOperations = [TooltipTitleOperation];
    private static readonly WebDomOperation[] TooltipImageOperations = [WebDomOperation.Attribute(WebAttributes.TooltipImage, converter: WebDomConverters.SafeImageSource)];
    private static readonly WebDomOperation[] TooltipImagePlacementOperations = [WebDomOperation.Attribute(WebAttributes.TooltipImagePlacement, converter: WebDomConverters.TooltipImagePlacementAttribute)];

    private static void RenderTooltipCard(WebRenderContext context, IHtmlElementBuilder target, WebDomOperation? nameOperation = null)
    {
        ReadOnlySpan<WebDomOperation> titleOperations = nameOperation is WebDomOperation operation ? [TooltipTitleOperation, operation] : TooltipTitleOperations;

        _ = RenderProperty<string?>(context, target, ITooltipComponent.TooltipTitleProperty, static (element, value) =>
        {
            if (!string.IsNullOrWhiteSpace(value))
                _ = element.Attribute(WebAttributes.TooltipTitle, value);
        }, titleOperations);

        _ = RenderProperty<string?>(context, target, ITooltipComponent.TooltipImageProperty, static (element, value) =>
        {
            if (WebUrlSafety.IsSafeImageSource(value))
                _ = element.Attribute(WebAttributes.TooltipImage, value);
        }, TooltipImageOperations);

        _ = RenderProperty<UITooltipImagePlacement?>(context, target, ITooltipComponent.TooltipImagePlacementProperty, static (element, value) =>
        {
            if (value is UITooltipImagePlacement placement && placement != UITooltipImagePlacement.Start)
                _ = element.Attribute(WebAttributes.TooltipImagePlacement, WebClassNames.TooltipImagePlacement(placement));
        }, TooltipImagePlacementOperations);
    }
}
