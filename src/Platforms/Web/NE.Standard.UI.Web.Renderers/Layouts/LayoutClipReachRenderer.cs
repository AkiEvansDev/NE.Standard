using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Html;
using NE.Standard.UI.Web.Abstractions.Rendering;

namespace NE.Standard.UI.Web.Renderers.Layouts;

/// <summary>
/// Marks an unframed layout panel (<c>data-ui-clip-reach</c>) when its unframed descendants protrude a focus halo, hover contour, thumb,
/// tab underline or hung glyph edge past its box, so <c>Overflow = Hidden</c> clips ordinary content at 0 px without slicing interactive chrome.
/// </summary>
internal static class LayoutClipReachRenderer
{
    public const string ClipReachAttribute = "data-ui-clip-reach";

    private const byte None = (byte)WebClipReach.None;
    private const byte Contour = (byte)WebClipReach.Contour;
    private const byte Glyph = (byte)WebClipReach.Glyph;

    private static readonly ConditionalWeakTable<CompiledView, ConcurrentDictionary<UIComponentId, byte>> ReachByView = [];

    public static void Render(WebRenderContext context, IHtmlElementBuilder root)
    {
        CompiledView view = context.ViewResolution.View;
        IWebRendererRegistry? renderers = context.Renderers;
        ConcurrentDictionary<UIComponentId, byte> cache = ReachByView.GetValue(view, static _ => new ConcurrentDictionary<UIComponentId, byte>());
        var reach = cache.GetOrAdd(context.Node.ComponentId, id => Compute(view, renderers, id));

        if (reach == Glyph)
            _ = root.Attribute(ClipReachAttribute, "glyph");
        else if (reach == Contour)
            _ = root.Attribute(ClipReachAttribute, "contour");
    }

    private static byte Compute(CompiledView view, IWebRendererRegistry? renderers, UIComponentId id)
    {
        if (HasStaticFrame(view, id))
            return None;

        var reach = None;
        IReadOnlyList<UIComponentId> children = view.Graph.GetChildren(id);

        for (var i = 0; i < children.Count; i++)
        {
            reach = CombineChild(view, renderers, children[i], reach);
            if (reach == Glyph)
                return Glyph;
        }

        foreach (UIComponentSlot slot in view.Graph.GetRequired(id).Slots)
        {
            if (slot.Kind != UIComponentSlotKind.Region)
                continue;

            reach = CombineChild(view, renderers, slot.RootComponentId, reach);
            if (reach == Glyph)
                return Glyph;
        }

        return reach;
    }

    private static byte CombineChild(CompiledView view, IWebRendererRegistry? renderers, UIComponentId childId, byte reach)
    {
        UIComponentNode child = view.Graph.GetRequired(childId);

        if (HasNegativeMargin(view, childId) && reach < Contour)
            reach = Contour;

        var childReach = ChildReach(view, renderers, childId, child.TypeKey);
        return childReach > reach ? childReach : reach;
    }

    private static bool HasStaticFrame(CompiledView view, UIComponentId id)
    {
        if (TryGetStatic(view, id, ISurfaceComponent.BackgroundProperty, out UIThemeColor? bg) && bg is not null)
            return true;

        if (TryGetStatic(view, id, ISurfaceComponent.BackgroundImageProperty, out string? image) && !string.IsNullOrWhiteSpace(image))
            return true;

        if (TryGetStatic(view, id, IBorderedComponent.BorderThicknessProperty, out UIResponsive<UIThickness>? border) && border is UIResponsive<UIThickness> b && HasPositiveSide(b))
            return true;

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

    private static bool HasPositiveSide(UIResponsive<UIThickness> responsive)
    {
        for (UIResponsiveTier tier = UIResponsiveTier.Base; tier <= UIResponsiveTier.Xxl; tier++)
        {
            if (responsive.Get(tier) is UIThickness t && (t.Left > 0 || t.Top > 0 || t.Right > 0 || t.Bottom > 0))
                return true;
        }

        return false;
    }

    private static bool HasNegativeMargin(CompiledView view, UIComponentId id)
        => TryGetStatic(view, id, IVisualComponent.MarginProperty, out UIResponsive<UIThickness>? margin) && margin is UIResponsive<UIThickness> m && HasNegativeSide(m);

    private static bool HasNegativeSide(UIResponsive<UIThickness> responsive)
    {
        for (UIResponsiveTier tier = UIResponsiveTier.Base; tier <= UIResponsiveTier.Xxl; tier++)
        {
            if (responsive.Get(tier) is UIThickness t && (t.Left < 0 || t.Top < 0 || t.Right < 0 || t.Bottom < 0))
                return true;
        }

        return false;
    }

    private static byte ChildReach(CompiledView view, IWebRendererRegistry? renderers, UIComponentId childId, string typeKey)
    {
        var customReach = renderers?.TryGet(typeKey, out IWebComponentRenderer? customRenderer) == true
            ? (byte)customRenderer.GetClipReach(view, childId)
            : None;
        if (customReach == Glyph)
            return Glyph;

        if (typeKey == StackPanelComponent.ComponentTypeKey)
        {
            if (TryGetStatic(view, childId, StackPanelComponent.GlyphEdgeProperty, out UIAlignment? edge) && edge is UIAlignment.Start or UIAlignment.End)
                return Glyph;

            return Max(customReach, Compute(view, renderers, childId));
        }

        if (typeKey == ContainerComponent.ComponentTypeKey
            || typeKey == PaneContainerComponent.ComponentTypeKey
            || typeKey == CollapsiblePanelComponent.ComponentTypeKey
            || typeKey == WrapPanelComponent.ComponentTypeKey
            || typeKey == AccordionComponent.ComponentTypeKey)
        {
            return Max(customReach, Compute(view, renderers, childId));
        }

        // Every IInputComponent (built-in or add-on) carries IsReadOnly in View.State and draws a focus edge, toggle wash or thumb.
        if (view.State.TryGetValue(childId, IInputComponent.IsReadOnlyProperty, out _))
        {
            if (view.Graph.TryGetSlot(childId, UIComponentSlotKind.Region, out _, RegionNames.HeaderAction))
                return Glyph;

            if (view.State.TryGetValue(childId, IRenamableItemsComponent.RenamableProperty, out CompiledUIPropertyValue? renamable)
                && (renamable.IsBind || renamable.Value is true))
            {
                return Glyph;
            }

            if (TryGetStatic(view, childId, IExpandableInputComponent.ExpandableProperty, out bool? expandable) && expandable == true
                && (!TryGetStatic(view, childId, IExpandableInputComponent.ShowExpandButtonProperty, out bool? showButton) || showButton != false))
            {
                return Glyph;
            }

            if (typeKey != TextInputComponent.ComponentTypeKey
                && TryGetStatic(view, childId, ICopyableInputComponent.CopyableProperty, out bool? copyable)
                && copyable == true)
            {
                return Glyph;
            }

            var inputReach = TryGetStatic(view, childId, IFieldInputComponent.ShowFocusEdgeProperty, out bool? showFocusEdge) && showFocusEdge == false
                ? None
                : Contour;
            return Max(customReach, inputReach);
        }

        if (typeKey == BreadcrumbsComponent.ComponentTypeKey || typeKey == TabsViewComponent.ComponentTypeKey)
            return Contour;

        if (typeKey == TabsComponent.ComponentTypeKey)
            return HasTabActions(view, childId) ? Glyph : Contour;

        if (typeKey == ExpanderComponent.ComponentTypeKey)
        {
            if (TryGetStatic(view, childId, ExpanderComponent.VariantProperty, out UIExpanderVariant? variant) && variant == UIExpanderVariant.Quiet)
                return view.Graph.TryGetSlot(childId, UIComponentSlotKind.Region, out _, RegionNames.HeaderAction) ? Glyph : Contour;

            return None;
        }

        if (typeKey == LanguageSwitcherComponent.ComponentTypeKey || typeKey == ThemeSwitcherComponent.ComponentTypeKey)
            return TryGetStatic(view, childId, ISwitcherComponent.VariantProperty, out UISwitcherVariant? switcherVariant) && switcherVariant == UISwitcherVariant.Field ? Contour : None;

        if (typeKey == FlyoutComponent.ComponentTypeKey && view.Graph.TryGetSlot(childId, UIComponentSlotKind.Region, out UIComponentSlot? anchorSlot, RegionNames.Anchor))
        {
            UIComponentId anchorId = anchorSlot.RootComponentId;
            var anchorReach = ChildReach(view, renderers, anchorId, view.Graph.GetRequired(anchorId).TypeKey);
            return Max(customReach, anchorReach == None && HasNegativeMargin(view, anchorId) ? Contour : anchorReach);
        }

        if (typeKey == KeyValueActionComponent.ComponentTypeKey)
            return !HasStaticFrame(view, childId) ? Contour : None;

        if (typeKey == ItemsViewComponent.ComponentTypeKey)
        {
            if (view.State.TryGetValue(childId, ItemsViewComponent.RowBleedProperty, out CompiledUIPropertyValue? rowBleed) && (rowBleed.IsBind || rowBleed.Value is true))
                return Contour;

            UIScrollMode hx = TryGetStatic(view, childId, IScrollableComponent.HorizontalScrollProperty, out UIScrollMode? horizontal) && horizontal is UIScrollMode h ? h : UIScrollMode.Disabled;
            UIScrollMode vy = TryGetStatic(view, childId, IScrollableComponent.VerticalScrollProperty, out UIScrollMode? vertical) && vertical is UIScrollMode v ? v : UIScrollMode.Auto;
            return hx == UIScrollMode.Disabled && vy == UIScrollMode.Disabled ? Contour : None;
        }

        if (typeKey == ButtonComponent.ComponentTypeKey)
        {
            return TryGetStatic(view, childId, IOverflowComponent.OverflowProperty, out UIOverflow? overflow) && overflow == UIOverflow.Show
                && TryGetStatic(view, childId, ITextBaseComponent.BadgePlacementProperty, out UITextBadgePlacement? placement)
                && placement is not null and not UITextBadgePlacement.Inline and not UITextBadgePlacement.Trailing
                ? Contour
                : None;
        }

        return customReach;
    }

    private static byte Max(byte first, byte second)
        => first >= second ? first : second;

    private static bool HasTabActions(CompiledView view, UIComponentId tabsId)
    {
        if (view.Graph.TryGetSlot(tabsId, UIComponentSlotKind.Region, out _, TabRegionNames.Action(0)))
            return true;

        foreach (UIComponentSlot slot in view.Graph.GetRequired(tabsId).Slots)
        {
            if (slot.Kind == UIComponentSlotKind.Region && slot.Key is { } key && key.StartsWith("tab-action:", StringComparison.Ordinal))
                return true;
        }

        return false;
    }
}
