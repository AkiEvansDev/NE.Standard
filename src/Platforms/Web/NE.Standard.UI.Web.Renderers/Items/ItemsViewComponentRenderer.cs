using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Globalization;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Indicators;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Regions;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Primitives.Items;
using NE.Standard.UI.Web.Abstractions.Html;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using NE.Standard.UI.Web.Renderers.Foundation;

namespace NE.Standard.UI.Web.Renderers.Items;

public sealed class ItemsViewComponentRenderer : ItemsCollectionRendererBase
{
    private const string ItemClassName = WebClassNames.ItemsViewItem;
    private const string FirstVisibleClassName = "ui-items-view__first-visible";
    private const string LastVisibleClassName = "ui-items-view__last-visible";
    private const string FadeYClassName = "ui-items-view__fade-y";

    // What a row may be drawn from and still be an option: words, marks, pictures and the boxes they stand in.
    private static readonly FrozenSet<string> PassiveTypeKeys = new[]
    {
        TextComponent.ComponentTypeKey, ParagraphComponent.ComponentTypeKey, IconComponent.ComponentTypeKey, BadgeComponent.ComponentTypeKey,
        ImageComponent.ComponentTypeKey, FileTileComponent.ComponentTypeKey, SeparatorComponent.ComponentTypeKey, SpinnerComponent.ComponentTypeKey, ProgressComponent.ComponentTypeKey,
        ContainerComponent.ComponentTypeKey, StackPanelComponent.ComponentTypeKey, WrapPanelComponent.ComponentTypeKey, SurfaceComponent.ComponentTypeKey,
        CardComponent.ComponentTypeKey, CardHeaderRegion.ComponentTypeKey, DefaultTextTemplate.ComponentTypeKey, DefaultEmptyTemplate.ComponentTypeKey,
        DefaultGroupTemplate.ComponentTypeKey
    }.ToFrozenSet(StringComparer.Ordinal);

    public override string ComponentTypeKey => ItemsViewComponent.ComponentTypeKey;

    protected override string ClassName => WebClassNames.ItemsView;

    protected override void RenderComponent(WebRenderContext context, IHtmlElementBuilder root)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);

        RenderLayout(context, root, ItemsViewComponent.LayoutTypeProperty, IOrientationComponent.OrientationProperty, ISpacingComponent.SpacingProperty);
        ResponsiveRenderer.ApplyResponsiveSpacing(context, root, ItemsViewComponent.ContentMaxWidthProperty, "--ui-items-view-content-max-width");
        RenderSelection(context, root);
        RenderVisibleKey(context, root, ItemsViewComponent.FirstVisibleKeyProperty, FirstVisibleClassName, WebValueKinds.FirstVisibleKey);
        RenderVisibleKey(context, root, ItemsViewComponent.LastVisibleKeyProperty, LastVisibleClassName, WebValueKinds.LastVisibleKey);

        // An option may hold no control of its own, so rows with buttons or fields are a list's items whatever the selection; rows that
        // are pressed without being chosen are options too, since the keyboard walks and presses them as a listbox's.
        var selectable = RenderSelectableRole(context, root);
        var listbox = (selectable || RowsAct(context)) && !RowsHoldControls(context);
        var announces = selectable && listbox;

        _ = root.Attribute("role", listbox ? "listbox" : "list");
        RenderAccessibleName(context, root);

        SelectionStyleRenderer.RenderSelectionStyle(context, root);
        RenderFlagClass(context, root, IRowHoverableComponent.RowHoverableProperty, "ui-items-view--row-hover");
        RenderFlagClass(context, root, ItemsViewComponent.RowBleedProperty, "ui-items-view--row-bleed");
        RenderEmptyStateSwitch(context, root);

        // Read by the stylesheet, which draws the ring in the skeleton's place and says so to the window engine (`--ui-window-look`).
        if (ReadRenderValue<UIItemsLoadingLook?>(context, ItemsViewComponent.LoadingLookProperty, null) == UIItemsLoadingLook.Indicator)
            _ = root.Class("ui-items-view--indicator");
        RenderDraggableRows(context, root);
        RenderRowsRemove(context, root);
        RenderDragSource(context, root);
        RenderTemplates(context, root);

        var grip = DrawsRowGrip(context);

        RegisterItemsTemplateMetadata(context, itemWrapperElementName: "div", itemWrapperClassName: ItemClassName, rowDecorator: grip ? RowGripDecorator : null, itemWrapperRole: listbox ? "option" : "listitem", announcesSelection: announces);
        RegisterItemsFilterSortMetadata(context);
        RenderItems(context, root, listbox, announces, grip);
    }

    /// <summary>
    /// The element the page writes the key of the row at the top or the foot onto, its own since the root's one writable value is the
    /// chosen key; drawn only where the key is bound, so a list nobody asks about reports nothing. Empty at first: the page always reports once.
    /// </summary>
    private static void RenderVisibleKey(WebRenderContext context, IHtmlElementBuilder root, UIProperty property, string className, string valueKind)
    {
        if (context.IsPresentationCopy || ResolveRenderValue<string?>(context, property, out _, out _) != WebRenderValueKind.Binding)
            return;

        _ = root.Element("div", holder =>
        {
            _ = holder.Class(className).Attribute("hidden").Attribute(WebAttributes.ValueKind, valueKind);
            _ = RenderValue<string?>(context, holder, property);
        });
    }

    /// <summary>Whether a row template holds anything a press lands on — a button, a field, a link — rather than only words and pictures.</summary>
    private static bool RowsHoldControls(WebRenderContext context)
    {
        CompiledView view = context.ViewResolution.View;

        foreach (UIComponentSlot slot in context.Node.Slots)
        {
            if (slot.Kind is UIComponentSlotKind.Template or UIComponentSlotKind.TemplateVariant && HoldsControl(view, slot.RootComponentId))
                return true;
        }

        return false;
    }

    private static bool HoldsControl(CompiledView view, UIComponentId componentId)
    {
        UIComponentNode node = view.Graph.GetRequired(componentId);

        if (!PassiveTypeKeys.Contains(node.TypeKey))
            return true;

        if (view.State.TryGetValue(componentId, IContextMenuButtonComponent.ShowContextMenuButtonProperty, out CompiledUIPropertyValue? moreButton)
            && moreButton?.Value is true)
        {
            return true;
        }

        foreach (UIComponentId child in node.Children)
        {
            if (HoldsControl(view, child))
                return true;
        }

        // A right-click menu is a popup of its own, not a control inside the row.
        foreach (UIComponentSlot slot in node.Slots)
        {
            if (slot.Kind != UIComponentSlotKind.ContextMenu && HoldsControl(view, slot.RootComponentId))
                return true;
        }

        return false;
    }

    private static void RenderItems(WebRenderContext context, IHtmlElementBuilder root, bool listbox, bool announces, bool grip)
    {
        (IReadOnlyList<object?> items, var isBound) = ResolveItems(context);

        UIItemsHostMode hostMode = ResolveHostMode(context);

        // Host properties apply either way; only the item content waits for the client.
        RenderItemsHost(context, root, WebClassNames.ItemsViewHost, items, isBound, ItemClassName, configureHost: host =>
        {
            ApplyHostScroll(context, host);
            // On the host, the scroll box: the overlay bar's room its tiers yield to is the scroller's own (ui-items-view.less).
            ResponsiveRenderer.ApplyResponsivePadding(context, host, ItemsViewComponent.PaddingProperty, "--ui-items-view-padding", $"[{WebAttributes.ItemsHost}]");
            ResponsiveRenderer.ApplyResponsiveSpacing(context, host, ItemsViewComponent.EndReserveProperty, "--ui-items-view-end-reserve", $"[{WebAttributes.ItemsHost}]");
            ApplyHostMode(host, hostMode);
            ApplyWindowProperties(context, host, hostMode);
            RenderSelectedKeys(context, host);
        }, renderItems: host =>
        {
            HashSet<string> selected = ResolveSelectedKeys(context);
            var virtualized = hostMode == UIItemsHostMode.Virtualized;
            // The first rows alone of all it holds: each says where it stands among them, as the table's rows do (table-row-indices.ts).
            var setSize = virtualized ? items.Count.ToString(CultureInfo.InvariantCulture) : null;

            // A virtualized host hands the client every value and only the first rows: the client draws the rest, headers included.
            RenderItemList(context, host, items, ItemClassName, decorateItem: (itemRoot, item, index) =>
            {
                _ = itemRoot.Attribute("role", listbox ? "option" : "listitem");
                MarkSelected(itemRoot, item, selected, announce: announces);

                if (setSize is not null)
                {
                    _ = itemRoot.Attribute("aria-setsize", setSize);
                    _ = itemRoot.Attribute("aria-posinset", (index + 1).ToString(CultureInfo.InvariantCulture));
                }
            }, appendItem: grip ? (itemRoot, _, _) => RenderRowGrip(context, itemRoot) : null, limit: virtualized ? VirtualizedFirstPaintRows : null, publishValues: virtualized);
        });

        RenderScrollFadeOverlay(context, root, FadeYClassName);
    }
}
