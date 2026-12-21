using System;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Html;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using NE.Standard.UI.Web.Renderers.Foundation;

namespace NE.Standard.UI.Web.Renderers.Layouts;

/// <summary>
/// Renders a flyout as an anchor/content pair; the placement class only carries the value, and
/// <c>anchored-popup.ts</c> positions and <c>FlyoutInteractionEngine</c> opens it client-side.
/// </summary>
public sealed class FlyoutComponentRenderer : WebComponentRendererBase
{
    internal const string GlyphHungAttribute = WebAttributes.GlyphHung;

    private static readonly WebDomOperation[] PlacementOperations = [WebDomOperation.Class(converter: WebDomConverters.FlyoutPlacementClass)];
    private static readonly WebDomOperation[] PanelNameOperations = [WebDomOperation.Attribute("aria-label", target: "." + WebClassNames.FlyoutContent, converter: WebDomConverters.NonBlankText)];

    public override string ComponentTypeKey => FlyoutComponent.ComponentTypeKey;

    protected override string ClassName => FlyoutRenderer.ClassName;

    protected override void RenderComponent(WebRenderContext context, IHtmlElementBuilder root)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);

        _ = root.Attribute(WebAttributes.ValueKind, WebValueKinds.FlyoutOpen);
        RenderFlagClass(context, root, FlyoutComponent.IsOpenProperty, WebClassNames.FlyoutOpen);

        if (HasQuietGlyphAnchor(context.ViewResolution.View, context.Node.ComponentId, out var anchorSize))
            _ = root.Attribute(GlyphHungAttribute, anchorSize);

        if (HasMenuContent(context.ViewResolution.View, context.Node.ComponentId))
            _ = root.Attribute(WebAttributes.FlyoutSheet);

        _ = RenderProperty<UIPopupPlacement?>(context, root, IPopupPlacementComponent.PopupPlacementProperty, static (target, value) =>
        {
            if (value is UIPopupPlacement placement)
                _ = target.Class(WebClassNames.FlyoutPlacement(placement));
        }, PlacementOperations);

        RenderFlagAttribute(context, root, FlyoutComponent.CloseOnBackdropProperty, WebAttributes.FlyoutNoBackdropClose, WebValueCondition.IsFalse);

        RenderFlagAttribute(context, root, FlyoutComponent.CloseOnEscapeProperty, WebAttributes.FlyoutNoEscapeClose, WebValueCondition.IsFalse);

        if (HasRegion(context, RegionNames.Anchor))
            FlyoutRenderer.RenderAnchor(root, anchor => RenderRegion(context, anchor, RegionNames.Anchor));

        if (HasRegion(context, RegionNames.Content))
        {
            var openOnFirstPaint = context.IsPresentationCopy || ReadRenderValue<bool?>(context, FlyoutComponent.IsOpenProperty, null) == true;
            var freshLoading = ReadRenderValue<UISurfaceLoadingMode?>(context, FlyoutComponent.LoadingModeProperty, UISurfaceLoadingMode.Subtle) == UISurfaceLoadingMode.Fresh;

            // The panel is the dialog, so the name is its own; unset, the client names it by what opened it. Closed flyout content stays
            // in an inert template until first open so unopened flyouts pay no DOM, style or layout cost.
            FlyoutRenderer.RenderContent(root, content =>
            {
                RenderAccessibleName(context, content, PanelNameOperations);

                if (freshLoading)
                    _ = content.Attribute(WebAttributes.SurfaceLoadingMode, "fresh");

                if (openOnFirstPaint)
                {
                    RenderRegion(context, content, RegionNames.Content);
                    return;
                }

                _ = content.Element("template", template =>
                {
                    _ = template.Attribute(WebAttributes.FlyoutTemplate);

                    if (context.ViewResolution.View.Graph.TryGetSlot(context.Node.ComponentId, UIComponentSlotKind.Region, out UIComponentSlot? contentSlot, RegionNames.Content))
                        context.WriteDeferredSubtreeAssets(template, contentSlot.RootComponentId);

                    RenderRegion(context, template, RegionNames.Content);
                });
            });
        }
    }

    private static bool HasQuietGlyphAnchor(CompiledView view, UIComponentId flyoutId, out string size)
    {
        size = string.Empty;

        if (!view.Graph.TryGetSlot(flyoutId, UIComponentSlotKind.Region, out UIComponentSlot? slot, RegionNames.Anchor))
            return false;

        UIComponentId anchorId = slot.RootComponentId;
        var typeKey = view.Graph.GetRequired(anchorId).TypeKey;

        if (typeKey == ButtonComponent.ComponentTypeKey || typeKey == SplitButtonComponent.ComponentTypeKey)
        {
            if (!TryGetStatic(view, anchorId, IButtonComponent.VariantProperty, out UIButtonVariant? variant)
                || variant is not (UIButtonVariant.Ghost or UIButtonVariant.Link)
                || HasValueOrBinding(view, anchorId, ITextBaseComponent.TitleProperty)
                || HasValueOrBinding(view, anchorId, ITextComponent.DescriptionProperty)
                || !HasValueOrBinding(view, anchorId, ITextBaseComponent.IconProperty))
            {
                return false;
            }

            _ = TryGetStatic(view, anchorId, IButtonComponent.SizeProperty, out UIResponsive<UISize>? buttonSize);
            size = AnchorSizeToken(buttonSize);
            return true;
        }

        if (typeKey == ThemeSwitcherComponent.ComponentTypeKey || typeKey == LanguageSwitcherComponent.ComponentTypeKey)
        {
            if (TryGetStatic(view, anchorId, ISwitcherComponent.VariantProperty, out UISwitcherVariant? switcherVariant) && switcherVariant == UISwitcherVariant.Field)
                return false;

            if (view.State.TryGetValue(anchorId, ISwitcherComponent.ButtonVariantProperty, out CompiledUIPropertyValue? buttonVariant)
                && (buttonVariant.IsBind || (buttonVariant.Value is UIButtonVariant v && v is not (UIButtonVariant.Ghost or UIButtonVariant.Link))))
            {
                return false;
            }

            _ = TryGetStatic(view, anchorId, ISwitcherComponent.SizeProperty, out UIResponsive<UISize>? switcherSize);
            var sizeSuffix = AnchorSizeToken(switcherSize);
            var prefix = typeKey == ThemeSwitcherComponent.ComponentTypeKey ? "theme" : "lang";
            size = sizeSuffix.Length == 0 ? prefix : $"{prefix}-{sizeSuffix}";
            return true;
        }

        return false;
    }

    private static bool TryGetStatic<T>(CompiledView view, UIComponentId id, UIProperty property, out T? value)
    {
        if (view.State.TryGetValue(id, property, out CompiledUIPropertyValue? prop) && !prop.IsBind && prop.Value is T typed)
        {
            value = typed;
            return true;
        }

        value = default;
        return false;
    }

    private static bool HasValueOrBinding(CompiledView view, UIComponentId id, UIProperty property)
        => view.State.TryGetValue(id, property, out CompiledUIPropertyValue? prop) && (prop.IsBind || prop.Value is not null);

    private static string AnchorSizeToken(UIResponsive<UISize>? size)
        => size?.Base switch
        {
            UISize.Small => "small",
            UISize.Large => "large",
            _ => string.Empty
        };

    private static bool HasMenuContent(CompiledView view, UIComponentId flyoutId)
        => view.Graph.TryGetSlot(flyoutId, UIComponentSlotKind.Region, out UIComponentSlot? slot, RegionNames.Content)
            && view.Graph.GetRequired(slot.RootComponentId).TypeKey == MenuComponent.ComponentTypeKey;
}
