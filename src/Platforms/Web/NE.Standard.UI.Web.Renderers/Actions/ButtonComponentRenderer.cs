using System;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Html;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using NE.Standard.UI.Web.Renderers.Foundation;

namespace NE.Standard.UI.Web.Renderers.Actions;

public sealed class ButtonComponentRenderer : ButtonRendererBase
{
    private static readonly WebDomOperation[] PressedOperations = [WebDomOperation.Attribute("aria-pressed", converter: WebDomConverters.AriaBooleanAttribute, convertsNull: true)];
    private static readonly WebDomOperation[] ShapeOperations = [WebDomOperation.Class(converter: WebDomConverters.ButtonShapeClass)];

    public override string ComponentTypeKey => ButtonComponent.ComponentTypeKey;

    protected override string ClassName => WebClassNames.Button;

    /// <summary>The button's look on an anchor where it links to an address (<see cref="ILinkableComponent.Url"/>), as a menu entry's is.</summary>
    protected override (string ElementName, string ClassName) ResolveRoot(WebRenderContext context)
        => DrawsLink(context) ? ("a", ClassName) : base.ResolveRoot(context);

    protected override void RenderComponent(WebRenderContext context, IHtmlElementBuilder root)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);

        var link = DrawsLink(context);

        RenderButtonChrome(context, root, isButtonElement: !link);
        RenderDrawerOpener(context, root);
        RenderDrawerPin(context, root);

        if (link)
            RenderLinkAddress(context, root, ILinkableComponent.UrlProperty);

        RenderPressed(context, root);
        RenderShape(context, root);
        RenderButtonLabel(context, root);
    }

    private static void RenderDrawerOpener(WebRenderContext context, IHtmlElementBuilder root)
    {
        CompiledView view = context.ViewResolution.View;

        _ = ResolveRenderValue(context, ButtonComponent.OpensDrawerProperty, out UISide? side, out _);

        if (DrawerRegion(view, side) is not string region)
            return;

        _ = root
            .Attribute(WebAttributes.DrawerToggle, region)
            .Attribute("aria-expanded", "false")
            .Attribute("aria-controls", WebAttributes.DrawerId(region));
    }

    private static string? DrawerRegion(CompiledView view, UISide? side)
    {
        var region = side switch
        {
            UISide.Left => RegionNames.LeftSide,
            UISide.Right => RegionNames.RightSide,
            _ => null
        };

        return region is null || view.Options.SideDrawers == UISideDrawers.Never || view.FindRegion(region) is null ? null : region;
    }

    private static void RenderDrawerPin(WebRenderContext context, IHtmlElementBuilder root)
    {
        _ = ResolveRenderValue(context, ButtonComponent.PinsDrawerProperty, out UISide? side, out _);

        if (DrawerRegion(context.ViewResolution.View, side) is not string region)
            return;

        _ = root
            .Attribute(WebAttributes.DrawerPin, region)
            .Attribute(WebAttributes.ValueKind, WebValueKinds.Pressed)
            .Attribute("aria-pressed", "false")
            .Attribute("aria-controls", WebAttributes.DrawerId(region));
    }

    /// <summary>A toggle's state: <c>aria-pressed</c> on the root, which the toggle engine flips and reads back as the value.</summary>
    private static void RenderPressed(WebRenderContext context, IHtmlElementBuilder root)
    {
        _ = ResolveRenderValue(context, ButtonComponent.PressedProperty, out bool? pressed, out CompiledUIBinding? binding);

        // A button that is neither pressed nor bound is no toggle, and a press on it flips nothing.
        if (pressed is null && binding is null)
            return;

        _ = root.Attribute(WebAttributes.ValueKind, WebValueKinds.Pressed);

        _ = RenderProperty<bool?>(context, root, ButtonComponent.PressedProperty, static (target, value) =>
            target.Attribute("aria-pressed", value == true ? "true" : "false"),
        PressedOperations);
    }

    private static void RenderShape(WebRenderContext context, IHtmlElementBuilder root)
        => _ = RenderProperty<UIShape?>(context, root, ButtonComponent.ShapeProperty, static (target, value) =>
        {
            if (value is UIShape shape && WebClassNames.ButtonShape(shape) is { Length: > 0 } className)
                _ = target.Class(className);
        }, ShapeOperations);
}
