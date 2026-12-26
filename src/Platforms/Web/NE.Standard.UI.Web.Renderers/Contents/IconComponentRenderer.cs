using System;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Html;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using NE.Standard.UI.Web.Renderers.Foundation;

namespace NE.Standard.UI.Web.Renderers.Contents;

public sealed class IconComponentRenderer : WebComponentRendererBase
{
    private static readonly TierClassFamily<UISize> SizeFamily = new(WebAttributes.TierSize, WebDomConverters.IconSizeClass, WebDomConverters.IconSizeTierClasses, WebClassNames.IconSize);
    private static readonly WebIconShapeSite IconShapeSite = new(IconComponent.IconProperty, IconComponent.ShapeProperty, IconComponent.IconFallbackProperty, WebAttributes.Icon);
    private static readonly WebDomOperation[] IconOperations = [.. IconValueRenderer.Operations, WebDomOperation.ToggleAttribute(WebAttributes.Icon, condition: WebValueCondition.DrawsIcon), IconShapeSite.StandInOperation];

    public override string ComponentTypeKey => IconComponent.ComponentTypeKey;

    protected override string ElementName => "span";

    protected override string ClassName => WebClassNames.Icon;

    protected override void RenderComponent(WebRenderContext context, IHtmlElementBuilder root)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);

        RenderTooltip(context, root);

        TierClassRenderer.Render(context, root, IconComponent.SizeProperty, SizeFamily);
        ThemeColorRenderer.RenderThemeColor(context, root, IconComponent.ColorProperty);
        IconValueRenderer.RenderIconShape(context, root, root, IconShapeSite);

        _ = RenderProperty<string?>(context, root, IconComponent.IconProperty, (target, value) =>
        {
            // The mark only where the value draws: a name from data with no letter or digit gets none, as icons.apply answers.
            if (IconValueRenderer.Draws(value))
            {
                _ = root.Attribute(WebAttributes.Icon);
                IconValueRenderer.RenderIconValue(target, value);
            }
        }, IconOperations);
    }
}
