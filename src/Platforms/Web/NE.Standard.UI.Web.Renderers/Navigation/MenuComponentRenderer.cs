using System;
using System.Collections.Generic;
using System.Text;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.BuiltIns.Models;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Html;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using NE.Standard.UI.Web.Renderers.Foundation;

namespace NE.Standard.UI.Web.Renderers.Navigation;

/// <summary>
/// Renders a list of menu entries, owning the direction; sub-entries are the nested menu in the entry's <c>Submenu</c> slot, a
/// compiled collection updated like any other row.
/// </summary>
public sealed class MenuComponentRenderer : ItemsCollectionRendererBase
{
    private const string ItemClassName = WebClassNames.MenuItemWrapper;
    private const string SubmenuClassName = WebClassNames.MenuSubmenu;
    // The client's own half of RenderSubmenu, for a row it builds (`menu-row-decorator.ts`).
    private const string RowDecoratorKind = "menu";

    /// <summary>On a menu's root drawing a dividing line before its pinned footer (<c>MenuComponent.ShowFooterSeparator</c>).</summary>
    public const string FooterSeparatorClassName = WebClassNames.MenuFooterSeparator;

    /// <summary>
    /// The operation that keeps the popup a menu fills — a right-click menu's host, a split button's list — marked with the menu's
    /// Surface (<see cref="WebAttributes.MenuSurface"/>, <c>menu-surface.ts</c>), run after the Surface's class.
    /// </summary>
    public const string MenuSurfaceOperationKind = "menu-surface";

    // Read only while it is a rail: its tiers fitted on the client as an orientation's are, and updated live when bound.
    private static readonly TierClassFamily<UISize> RailSizeFamily = new(WebAttributes.TierSize, WebDomConverters.MenuRailSizeClass, WebDomConverters.MenuRailSizeTierClasses, WebClassNames.MenuRailSize);
    private static readonly WebDomOperation[] SurfaceOperations = [SurfaceStyleRenderer.SurfaceClassOperation, WebDomOperation.Custom(MenuSurfaceOperationKind)];

    public override string ComponentTypeKey => MenuComponent.ComponentTypeKey;

    protected override string ClassName => WebClassNames.Menu;

    protected override (string ElementName, string ClassName) ResolveRoot(WebRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _ = ResolveRenderValue(context, MenuComponent.IsFooterProperty, out bool? isFooter, out _);
        return isFooter == true ? ("div", WebClassNames.MenuFooter) : base.ResolveRoot(context);
    }

    protected override void RenderComponent(WebRenderContext context, IHtmlElementBuilder root)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);

        _ = ResolveRenderValue(context, MenuComponent.IsFooterProperty, out bool? isFooter, out _);

        if (isFooter == true)
        {
            _ = root.Class(CollapsibleChromeRenderer.ContentClassName);
            RenderEmptyStateSwitch(context, root);

            if (RequiresClientTemplates(context))
            {
                RenderTemplates(context, root);
                RegisterItemsTemplateMetadata(context, itemWrapperElementName: "div", itemWrapperClassName: ItemClassName, rowDecorator: RowDecoratorKind);
            }

            RegisterItemsFilterSortMetadata(context);
            RenderItems(context, root, collapsibleContent: false);
            return;
        }

        OrientationStyleRenderer.RenderOrientation(context, root, IOrientationComponent.OrientationProperty);

        // Render-time only: a nested menu is its entry's block, folded and flown out by the group engine through the wrapper above it.
        _ = ResolveRenderValue(context, MenuComponent.NestedProperty, out bool? nested, out _);

        if (nested == true)
            _ = root.Class(WebClassNames.MenuNested);

        // Render-time only: a rail is a shape of the page, drawn by the stylesheet and read by the group engine to fly its groups out.
        // The base tier's shape is drawn; a menu whose tiers differ names its rail tiers, and the client draws the width's.
        _ = ResolveRenderValue(context, MenuComponent.DisplayProperty, out UIResponsive<UIMenuDisplay>? display, out _);

        UIResponsive<UIMenuDisplay> shape = display ?? UIMenuDisplay.List;
        var rail = shape.Base == UIMenuDisplay.Rail;
        var railTiers = RailTiers(shape);
        var everRail = rail || railTiers is not null;
        var everList = !rail || railTiers is not null;

        if (rail)
            _ = root.Class(WebClassNames.MenuRail);

        if (railTiers is not null)
            _ = root.Attribute(WebAttributes.MenuRailTiers, railTiers);

        if (everRail)
            TierClassRenderer.Render(context, root, MenuComponent.SizeProperty, RailSizeFamily);

        _ = ResolveRenderValue(context, MenuComponent.ShowSearchProperty, out bool? search, out _);

        if (search == true)
            _ = root.Attribute(WebAttributes.MenuSearch);

        RenderFlagClass(context, root, MenuComponent.ShowDividerProperty, WebClassNames.MenuDivider);
        RenderFlagClass(context, root, MenuComponent.ShowFooterSeparatorProperty, FooterSeparatorClassName);

        ResponsiveRenderer.ApplyResponsivePadding(context, root, MenuComponent.PaddingProperty, WebResponsiveCss.PaddingVariable);
        ResponsiveRenderer.ApplyResponsiveSpacing(context, root, ISpacingComponent.SpacingProperty, "--ui-menu-spacing");

        RenderMenuRole(context, root);

        // A rail at every width has nothing left to fold: no fold, and no head to carry a drawer's pin. A menu that is a list at some
        // width keeps both for it; the rail's styles leave them unread (ui-menu.less, ui-collapsible.less).
        CollapsibleChromeRenderer.RenderCollapsible(context, root, folds: everList, pinSide: everList ? DrawerPinSide(context) : null);
        SelectionStyleRenderer.RenderSelectionStyle(context, root);
        RenderEmptyStateSwitch(context, root);
        SurfaceStyleRenderer.RenderSurface(context, root, ISurfaceStyleComponent.SurfaceProperty, SurfaceOperations);
        RenderPopupSurface(context);

        if (RequiresClientTemplates(context))
        {
            RenderTemplates(context, root);
            RegisterItemsTemplateMetadata(context, itemWrapperElementName: "div", itemWrapperClassName: ItemClassName, rowDecorator: RowDecoratorKind);
        }
        else if (search == true && context.ViewResolution.View.Graph.TryGetSlot(context.Node.ComponentId, UIComponentSlotKind.EmptyTemplate, out UIComponentSlot? emptySlot))
        {
            _ = root.Element("template", template =>
            {
                _ = template.Attribute(WebAttributes.EmptyTemplate);
                context.Renderer.RenderComponent(context.AsTemplate(template), emptySlot.RootComponentId);
            });
        }

        RegisterItemsFilterSortMetadata(context);

        RenderItems(context, root, collapsibleContent: true);

        if (context.ViewResolution.View.Graph.TryGetSlot(context.Node.ComponentId, UIComponentSlotKind.Region, out _, RegionNames.Footer))
            RenderRegion(context, root, RegionNames.Footer);
    }

    private static bool RequiresClientTemplates(WebRenderContext context)
    {
        if (HasClientItems(context))
            return true;

        CompiledView view = context.ViewResolution.View;
        return context.Metadata.IsExposed(new UIPropertyAddress(context.Node.ComponentId, IItemsComponent.ItemsProperty))
            || NeedsClientItemValues(view, context.Node.ComponentId);
    }

    private static bool HasClientItems(WebRenderContext context)
    {
        CompiledView view = context.ViewResolution.View;

        return view.State.TryGetValue(context.Node.ComponentId, IItemsComponent.ItemsProperty, out CompiledUIPropertyValue? propertyValue)
            && propertyValue is { IsBind: true, BindingId: UIBindingId bindingId }
            && NeedsClientItemBinding(context, view.Bindings.GetRequired(bindingId));
    }

    /// <summary>The tiers the menu is a rail in, as <see cref="WebAttributes.MenuRailTiers"/> lists them; null where it is one shape at every width.</summary>
    private static string? RailTiers(UIResponsive<UIMenuDisplay> display)
    {
        StringBuilder tiers = new();
        var count = 0;

        for (UIResponsiveTier tier = UIResponsiveTier.Base; tier <= UIResponsiveTier.Xxl; tier++)
        {
            if (display.Resolve(tier) != UIMenuDisplay.Rail)
                continue;

            _ = (count++ == 0 ? tiers : tiers.Append(' ')).Append(WebResponsiveCss.TierWord(tier));
        }

        return count is 0 or (int)UIResponsiveTier.Xxl + 1 ? null : tiers.ToString();
    }

    /// <summary>
    /// A split button's list and a popup's submenu are a menu of their own, named by <c>AccessibleName</c>; a right-click menu's host
    /// already is the menu and names itself. A menu standing in the page (a sidebar's) is a group where it is named, so the name has
    /// a role to stand on, and an id the shell's side landmark names itself by, so a pushed name renames the side with the menu.
    /// </summary>
    private static void RenderMenuRole(WebRenderContext context, IHtmlElementBuilder root)
    {
        if (IsContextMenuRoot(context))
            return;

        if (IsPopupMenu(context, context.Node))
        {
            _ = root.Attribute("role", "menu");
        }
        else if (HasWords(context, IAccessibleNameComponent.AccessibleNameProperty))
        {
            _ = root.Attribute("role", "group");

            // One element per component outside a template: a row's menu drawn again and again would repeat the id.
            if (!context.IsTemplate && !context.IsPresentationCopy && context.Node.ContextParameterCount == 0)
                _ = root.Attribute("id", WebAttributes.MenuNameId(context.Node.ComponentId));
        }
        else
        {
            return;
        }

        RenderAccessibleName(context, root);
    }

    /// <summary>
    /// Whether the menu opens as a popup — a right-click menu (the render says so), a split button's list, or a submenu of one — rather
    /// than standing on the page as a sidebar or a bar; only a popup's entries are menu items to a screen reader.
    /// </summary>
    internal static bool IsPopupMenu(WebRenderContext context, UIComponentNode menu)
        => context.IsPopupMenu || IsSplitButtonList(context.ViewResolution.View, menu);

    /// <summary>A split button's list, or a submenu of one: the slot says so, since a split button renders its list as a plain region.</summary>
    private static bool IsSplitButtonList(CompiledView view, UIComponentNode menu)
    {
        if (OwnerSlot(view, menu) is not (UIComponentNode owner, UIComponentSlot slot))
            return false;

        return IsSplitButtonRegion(owner, slot)
            || (slot.Kind == UIComponentSlotKind.TemplateVariant && owner.TypeKey == MenuComponent.ComponentTypeKey && IsSplitButtonList(view, owner))
            || (slot.Kind == UIComponentSlotKind.Region && slot.Key == RegionNames.Footer && owner.TypeKey == MenuComponent.ComponentTypeKey && IsSplitButtonList(view, owner));
    }

    private static bool IsSplitButtonRegion(UIComponentNode owner, UIComponentSlot slot)
        => slot.Kind == UIComponentSlotKind.Region && owner.TypeKey == SplitButtonComponent.ComponentTypeKey && slot.Key == RegionNames.Menu;

    /// <summary>The menu a right-click menu's host holds directly, rather than an entry's submenu inside it.</summary>
    private static bool IsContextMenuRoot(WebRenderContext context)
    {
        if (!context.IsPopupMenu)
            return false;

        return OwnerSlot(context.ViewResolution.View, context.Node) is not (UIComponentNode owner, UIComponentSlot slot)
            || slot.Kind != UIComponentSlotKind.TemplateVariant
            || owner.TypeKey != MenuComponent.ComponentTypeKey;
    }

    private static (UIComponentNode Owner, UIComponentSlot Slot)? OwnerSlot(CompiledView view, UIComponentNode node)
    {
        if (node.ParentId is not UIComponentId parentId || !view.Graph.TryGet(parentId, out UIComponentNode? owner))
            return null;

        foreach (UIComponentSlot slot in owner.Slots)
        {
            if (slot.RootComponentId == node.ComponentId)
                return (owner, slot);
        }

        return null;
    }

    /// <summary>The side whose drawer the menu offers to pin (<c>MenuComponent.DrawerPin</c>): the side region it stands in.</summary>
    private static string? DrawerPinSide(WebRenderContext context)
    {
        CompiledView view = context.ViewResolution.View;

        if (!ReadRenderValue(context, MenuComponent.DrawerPinProperty, false) || view.Options.SideDrawers == UISideDrawers.Never)
            return null;

        for (UIComponentId? id = context.Node.ComponentId; id is UIComponentId current; id = view.Graph.GetRequired(current).ParentId)
        {
            for (var i = 0; i < view.Regions.Length; i++)
            {
                if (view.Regions[i].RootComponentId == current)
                    return view.Regions[i].Key is RegionNames.LeftSide or RegionNames.RightSide ? view.Regions[i].Key : null;
            }
        }

        return null;
    }

    /// <summary>
    /// Marks the popup the menu fills — the right-click menu's host, the split button's list, rendered just above it — with the menu's
    /// Surface, which names the popup's ground; a submenu stands in its group instead.
    /// </summary>
    private static void RenderPopupSurface(WebRenderContext context)
    {
        if (!IsContextMenuRoot(context) && !(OwnerSlot(context.ViewResolution.View, context.Node) is (UIComponentNode owner, UIComponentSlot slot) && IsSplitButtonRegion(owner, slot)))
            return;

        _ = ResolveRenderValue(context, ISurfaceStyleComponent.SurfaceProperty, out UISurfaceStyle? surface, out _);

        if (surface is UISurfaceStyle style)
            _ = context.Html.Attribute(WebAttributes.MenuSurface, WebClassNames.SurfaceStyleToken(style));
    }

    /// <summary>Renders the entries into an inner host element, which the client's descendant-only host lookup requires.</summary>
    private static void RenderItems(WebRenderContext context, IHtmlElementBuilder root, bool collapsibleContent)
    {
        (IReadOnlyList<object?> items, var isBound) = ResolveItems(context);
        var icons = CarriesIcon(items);

        RenderItemsHost(context, root, WebClassNames.MenuHost, items, isBound, ItemClassName,
            configureHost: host =>
            {
                if (collapsibleContent)
                    _ = host.Class(CollapsibleChromeRenderer.ContentClassName);

                if (icons)
                    _ = host.Attribute(WebAttributes.MenuIcons);
            },
            decorateItem: (itemRoot, item, _) => DecorateRow(context, itemRoot, item),
            appendItem: (itemRoot, item, _) => RenderRowTrailing(context, itemRoot, item)
        );
    }

    private static void DecorateRow(WebRenderContext context, IHtmlElementBuilder itemRoot, object? item)
    {
        if (HasContextMenuButton(context, itemRoot, item))
            _ = itemRoot.Class(WebClassNames.MenuItemWithMore);
    }

    private static void RenderRowTrailing(WebRenderContext context, IHtmlElementBuilder itemRoot, object? item)
    {
        if (HasContextMenuButton(context, itemRoot, item))
            RenderContextMenuTriggerButton(context, itemRoot, WebClassNames.MenuItemMore);

        RenderSubmenu(context, itemRoot, item);
    }

    private static bool HasContextMenuButton(WebRenderContext context, IHtmlElementBuilder itemRoot, object? item)
        => item is IMenuItemModel { Kind: not (UIMenuItemKind.Header or UIMenuItemKind.Separator) }
            && ReadItemRootValue<bool?>(context, itemRoot, item, IContextMenuButtonComponent.ShowContextMenuButtonProperty) == true;

    /// <summary>Whether an entry of these, not a caption or a rule, carries an icon: the others keep its room (<c>menu-icons.ts</c>).</summary>
    private static bool CarriesIcon(IReadOnlyList<object?> items)
    {
        foreach (var item in items)
        {
            if (item is IMenuItemModel { Kind: not (UIMenuItemKind.Header or UIMenuItemKind.Separator) } model && IconValueRenderer.Draws(model.Icon))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Marks an entry's wrapper by its kind and renders its sub-entries as the nested menu under it; the client's row decorator builds
    /// the same row for a live one, so the two must match.
    /// </summary>
    private static void RenderSubmenu(WebRenderContext context, IHtmlElementBuilder itemRoot, object? item)
    {
        if (item is not IMenuItemModel model)
            return;

        // A caption's or a rule's row takes its own width along a bar, not an entry's.
        if (model.Kind is UIMenuItemKind.Header or UIMenuItemKind.Separator)
            _ = itemRoot.Attribute(WebAttributes.MenuPassiveRow);

        if (!HasChildren(model) || !context.ViewResolution.View.Graph.TryGetSlot(context.Node.ComponentId, UIComponentSlotKind.TemplateVariant, out _, MenuComponent.SubmenuTemplateKey))
            return;

        // On the wrapper, not the entry: what opens and closes is the wrapper's whole block.
        _ = itemRoot.Attribute(WebAttributes.MenuGroup);

        // The group's own entry counts too, as the entries render the model's Selected (DefaultMenuItemTemplate).
        if (HoldsCurrent(model))
            _ = itemRoot.Attribute(WebAttributes.MenuHoldsCurrent);

        // A select's choices never unfold inline: the engine flies them out beside the entry, folded menu or not.
        if (model.Kind == UIMenuItemKind.Select)
            _ = itemRoot.Attribute(WebAttributes.MenuSelect);

        // Written here so the group arrives open, rather than shifting every entry below it after the first paint.
        if (model.Expanded == true)
            _ = itemRoot.Attribute(WebAttributes.MenuOpen);

        RenderNamedTemplateSlot(context, itemRoot, item, MenuComponent.SubmenuTemplateKey, SubmenuClassName);
    }

    private static bool HasChildren(IMenuItemModel model)
    {
        foreach (IMenuItemModel _ in model.Items)
            return true;

        return false;
    }

    private static bool HoldsCurrent(IMenuItemModel model)
    {
        if (model.Selected == true)
            return true;

        foreach (IMenuItemModel child in model.Items)
        {
            if (HoldsCurrent(child))
                return true;
        }

        return false;
    }
}
