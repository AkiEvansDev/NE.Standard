using System;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Web.Abstractions.Html;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using NE.Standard.UI.Web.Renderers.Foundation;
using NE.Standard.UI.Web.Renderers.Layouts;

namespace NE.Standard.UI.Web.Renderers.Contents;

/// <summary>Renders a key-value row's template the way a container renders, plus the editing flag the row's stylesheet reads.</summary>
/// <remarks>A row the server stamps gets the flag from the list renderer through <see cref="RenderEditing"/> instead of from here.</remarks>
public sealed class DefaultRowTemplateRenderer : WebComponentRendererBase
{
    public override string ComponentTypeKey => DefaultRowTemplate.ComponentTypeKey;

    protected override string ClassName => WebClassNames.Container;

    protected override void RenderComponent(WebRenderContext context, IHtmlElementBuilder root)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);

        ContainerStyleRenderer.RenderContainerStyle(context, root);
        ContainerComponentRenderer.RenderTracks(context, root, ContainerComponent.ColumnsProperty, ContainerComponentRenderer.ColumnsVariable, WebAttributes.ColumnLimits);
        ContainerComponentRenderer.RenderTracks(context, root, ContainerComponent.RowsProperty, ContainerComponentRenderer.RowsVariable, WebAttributes.RowLimits);
        ContainerComponentRenderer.RenderSpacing(context, root);
        ResponsiveRenderer.ApplyResponsiveSpacing(context, root, ContainerComponent.ScrollbarAirProperty, ContainerComponentRenderer.ScrollbarAirVariable);
        RenderEditing(context, root);
        ItemAbilitiesRenderer.RenderItemAbilities(context, root);
        RenderTooltip(context, root);
        RenderChildren(context, root);
    }

    /// <summary>The one flag that turns a row into its own editor.</summary>
    internal static void RenderEditing(WebRenderContext context, IHtmlElementBuilder root)
        => RenderFlagAttribute(context, root, DefaultRowTemplate.EditingProperty, WebAttributes.RowEditing);
}
