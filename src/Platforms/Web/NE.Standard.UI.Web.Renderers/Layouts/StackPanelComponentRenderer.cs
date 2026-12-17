using System;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Html;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using NE.Standard.UI.Web.Renderers.Foundation;

namespace NE.Standard.UI.Web.Renderers.Layouts;

public sealed class StackPanelComponentRenderer : WebComponentRendererBase
{
    // Render-time only, its tiers fitted on the client as a size's are: the panel has no size of its own on the attribute.
    private static readonly TierClassFamily<UISize> LineOnFamily = new(WebAttributes.TierSize, FirstLineOnControlClassName);
    private static readonly TierClassFamily<UITextType> ControlOnLineFamily = new(WebAttributes.TierLayout, ControlOnTextLineClassName);

    public override string ComponentTypeKey => StackPanelComponent.ComponentTypeKey;

    protected override string ClassName => WebClassNames.StackPanel;

    protected override void RenderComponent(WebRenderContext context, IHtmlElementBuilder root)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);

        ContainerStyleRenderer.RenderContainerStyle(context, root);
        LayoutClipReachRenderer.Render(context, root);

        OrientationStyleRenderer.RenderOrientation(context, root, IOrientationComponent.OrientationProperty);

        ResponsiveRenderer.ApplyResponsiveSpacing(context, root, ISpacingComponent.SpacingProperty, "--ui-stack-panel-spacing");

        RenderFlagClass(context, root, StackPanelComponent.WrapProperty, "ui-stack-panel--wrap");

        // A first child standing in a field's caption row (ui-stack-panel.less): a label over a control, level with the boxes beside it.
        RenderFlagClass(context, root, StackPanelComponent.FirstChildAsCaptionProperty, "ui-stack-panel--caption-first");

        // The edge an icon button at its end hangs past (ui-button.less).
        var glyphEdge = ReadRenderValue<UIAlignment?>(context, StackPanelComponent.GlyphEdgeProperty, null) switch
        {
            UIAlignment.Start => WebClassNames.StackPanelGlyphStart,
            UIAlignment.End => WebClassNames.StackPanelGlyphEnd,
            _ => null
        };

        if (glyphEdge is not null)
            _ = root.Class(glyphEdge);

        // The button size whose middle the first child's first line stands on (ui-stack-panel.less).
        TierClassRenderer.Write(root, ReadRenderValue<UIResponsive<UISize>?>(context, StackPanelComponent.FirstLineOnControlProperty, null), LineOnFamily);

        // The text role line height a horizontal row of controls centres on (ui-stack-panel.less).
        TierClassRenderer.Write(root, ReadRenderValue<UIResponsive<UITextType>?>(context, StackPanelComponent.ControlOnTextLineProperty, null), ControlOnLineFamily);

        RenderChildren(context, root);
    }

    private static string FirstLineOnControlClassName(UISize size)
        => size switch
        {
            UISize.Small => WebClassNames.StackPanelLineOnSmall,
            UISize.Large => WebClassNames.StackPanelLineOnLarge,
            _ => WebClassNames.StackPanelLineOnMedium
        };

    private static string ControlOnTextLineClassName(UITextType textType)
        => textType switch
        {
            UITextType.Display => WebClassNames.StackPanelOnLineDisplay,
            UITextType.Title => WebClassNames.StackPanelOnLineTitle,
            UITextType.Subtitle => WebClassNames.StackPanelOnLineSubtitle,
            UITextType.Caption => WebClassNames.StackPanelOnLineCaption,
            UITextType.Overline => WebClassNames.StackPanelOnLineOverline,
            _ => WebClassNames.StackPanelOnLineBody
        };
}
