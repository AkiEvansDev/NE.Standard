using System;
using System.Globalization;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Web.Abstractions.Html;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using NE.Standard.UI.Web.Renderers.Foundation;

namespace NE.Standard.UI.Web.Renderers.Layouts;

/// <summary>A separator the viewer drags; what it moves is the parent container's tracks, and <c>grid-splitter-engine.ts</c> does the moving.</summary>
public sealed class GridSplitterComponentRenderer : WebComponentRendererBase
{
    private static readonly WebDomOperation[] StepOperations = [WebDomOperation.Attribute(WebAttributes.SplitterStep, converter: WebDomConverters.PositiveNumber)];
    private static readonly WebDomOperation[] PositionOperations = [WebDomOperation.Attribute(WebAttributes.SplitterPosition, converter: WebDomConverters.Share)];

    public override string ComponentTypeKey => GridSplitterComponent.ComponentTypeKey;

    protected override string ClassName => WebClassNames.GridSplitter;

    protected override void RenderComponent(WebRenderContext context, IHtmlElementBuilder root)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);

        // Render-time only: which axis a bar divides at each breakpoint is part of the compiled layout; tier-class.ts swaps the class by width.
        _ = ResolveRenderValue(context, IOrientationComponent.OrientationProperty, out UIResponsive<UIOrientation>? orientation, out _);
        UIResponsive<UIOrientation> responsiveOrientation = orientation ?? UIOrientation.Vertical;
        UIOrientation resolved = responsiveOrientation.Base;

        RenderTooltip(context, root);
        OrientationStyleRenderer.WriteOrientation(root, responsiveOrientation);
        _ = root.Attribute("role", "separator");
        _ = root.Attribute("tabindex", "0");
        _ = root.Attribute("aria-orientation", resolved == UIOrientation.Vertical ? "vertical" : "horizontal");
        RenderAccessibleName(context, root, UIStrings.SplitterName);

        _ = RenderProperty<double?>(context, root, GridSplitterComponent.StepProperty, static (target, value) =>
        {
            if (value is double step && step > 0)
                _ = target.Attribute(WebAttributes.SplitterStep, step.ToString(CultureInfo.InvariantCulture));
        }, StepOperations);

        ThemeColorRenderer.RenderThemeColor(context, root, GridSplitterComponent.ColorProperty);

        // Bound, the share comes back through the value engine (grid-splitter-engine.ts), which reads it off the root.
        _ = root.Attribute(WebAttributes.ValueKind, WebValueKinds.SplitterPosition);

        _ = RenderProperty<double?>(context, root, GridSplitterComponent.PositionProperty, static (target, value) =>
        {
            if (value is double share and >= 0 and <= 1)
                _ = target.Attribute(WebAttributes.SplitterPosition, share.ToString(CultureInfo.InvariantCulture));
        }, PositionOperations);
    }
}
