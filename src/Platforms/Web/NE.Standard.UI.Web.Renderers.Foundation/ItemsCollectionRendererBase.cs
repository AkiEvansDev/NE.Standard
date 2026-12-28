using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Data;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.BuiltIns.Models;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Items;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Resolution;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Items;
using NE.Standard.UI.Primitives.Json;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Html;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;

namespace NE.Standard.UI.Web.Renderers.Foundation;

/// <summary>Shared template and item-rendering logic for components that render item collections.</summary>
public abstract class ItemsCollectionRendererBase : WebComponentRendererBase
{
    private const string DefaultTemplateName = "default";
    private const string ItemsQueryClassName = "ui-items-query";
    // ShowEmptyTemplate off, on an empty-state host's root; the stylesheet alone reads it (mixins/empty-state.less).
    private const string NoEmptyAttribute = "data-ui-no-empty";
    private const string DropTargetAttribute = "data-ui-drop-target";

    /// <summary>The client's row decorator that gives a row it builds its grip (<see cref="RenderRowGrip"/>).</summary>
    protected const string RowGripDecorator = "grip";

    /// <summary>The client's row decorator that gives a composite row its trailing <c>⋮</c> button (<see cref="RenderRowContextMenuButton"/>).</summary>
    protected const string RowMoreDecorator = "more";

    /// <summary>What a virtualized static host paints before the client runs; the client takes over from these rows and holds the rest as values.</summary>
    protected const int VirtualizedFirstPaintRows = 40;

    // Every items component registers these same lists, so they are built once rather than per instance.
    private static readonly TierClassFamily<UIItemsLayoutType> LayoutTypeFamily = new(WebAttributes.TierLayout, WebDomConverters.ItemsViewLayoutClass, WebDomConverters.ItemsViewLayoutTierClasses, WebClassNames.ItemsViewLayout);
    private static readonly WebDomOperation[] SelectionModeOperations = [WebDomOperation.Attribute(WebAttributes.Selection, converter: WebDomConverters.SelectionModeAttribute)];
    private static readonly WebDomOperation[] ItemsQueryOperations = [WebDomOperation.Attribute(WebAttributes.ItemsQuery, converter: WebDomConverters.ItemsQueryAttribute)];
    private static readonly WebDomOperation[] SelectedKeysOperations = [WebDomOperation.Attribute(WebAttributes.SelectedKeys, $"[{WebAttributes.ItemsHost}]", WebDomConverters.SelectedKeysAttribute)];

    protected static void RenderLayout(WebRenderContext context, IHtmlElementBuilder root, UIProperty layoutTypeProperty, UIProperty orientationProperty, UIProperty spacingProperty)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);

        TierClassRenderer.Render(context, root, layoutTypeProperty, LayoutTypeFamily);

        OrientationStyleRenderer.RenderOrientation(context, root, orientationProperty);

        ResponsiveRenderer.ApplyResponsiveSpacing(context, root, spacingProperty, "--ui-items-view-spacing");
    }

    /// <summary>Writes the selection mode and the single key onto the root; one element holds one writable value, so the list goes on the host.</summary>
    protected static void RenderSelection(WebRenderContext context, IHtmlElementBuilder root)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);

        // The root takes the focus and the arrows walk its rows, whatever the mode: a host that only opens rows is walked too.
        _ = root.Attribute("tabindex", "0");

        _ = RenderProperty<UISelectionMode?>(context, root, ISelectableItemsComponent.SelectionModeProperty, static (target, value) =>
        {
            if (value is UISelectionMode mode)
                _ = target.Attribute(WebAttributes.Selection, WebCssValues.SelectionMode(mode));
        }, SelectionModeOperations);

        RenderSelectedKey(context, root);

        RenderItemsQuery(context, root);
    }

    /// <summary>
    /// The viewer's terms (a header's sort, a filter row) as JSON on their own hidden element, since the root's one writable value
    /// is the chosen key. An engine writes the attribute and raises <c>change</c>; the rule watcher re-syncs on either side's write.
    /// </summary>
    protected static void RenderItemsQuery(WebRenderContext context, IHtmlElementBuilder root)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);

        _ = root.Element("div", query =>
        {
            _ = query.Class(ItemsQueryClassName).Attribute("hidden").Attribute(WebAttributes.ValueKind, WebValueKinds.ItemsQuery);
            _ = RenderProperty<UIItemsQuery?>(context, query, IItemsComponent.QueryProperty, static (target, value) =>
            {
                if (value is { IsEmpty: false })
                    _ = target.Attribute(WebAttributes.ItemsQuery, JsonSerializer.Serialize(value, UIWireJson.Options));
            }, ItemsQueryOperations);
        });
    }

    /// <summary>
    /// Marks a rendered row as chosen when its key is among the chosen ones; <paramref name="announce"/> says it to a screen reader
    /// too, for a row whose role carries a selection (an option, a grid's row, a tree item).
    /// </summary>
    protected static void MarkSelected(IHtmlElementBuilder row, object? item, HashSet<string> selected, bool announce = false)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(selected);

        var chosen = item is IBindableItem { Id: { } id } && selected.Contains(id);

        if (chosen)
            _ = row.Attribute(WebAttributes.Selected);

        if (announce)
            _ = row.Attribute("aria-selected", chosen ? "true" : "false");
    }

    /// <summary>The selection mode the render knows: the authored one, or this session's where it is bound; null where neither is known.</summary>
    protected static UISelectionMode? ResolveSelectionMode(WebRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _ = ResolveRenderValue(context, ISelectableItemsComponent.SelectionModeProperty, out UISelectionMode? mode, out _);

        return mode;
    }

    /// <summary>
    /// Whether a press on a row raises a command of the host's — a click, an open or a remove on a template the rows wear — as against
    /// rows that are only read: such a host is walked and pressed from the keyboard as a chosen one is.
    /// </summary>
    protected static bool RowsAct(WebRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        CompiledView view = context.ViewResolution.View;

        foreach (UIComponentSlot slot in context.Node.Slots)
        {
            if (slot.Kind is UIComponentSlotKind.Template or UIComponentSlotKind.TemplateVariant && RaisesRowCommand(view, slot.RootComponentId))
                return true;
        }

        return false;
    }

    private static bool RaisesRowCommand(CompiledView view, UIComponentId componentId)
        => HasRowEvent(view, componentId, EventNames.Click)
            || HasRowEvent(view, componentId, EventNames.Open)
            || HasRowEvent(view, componentId, EventNames.Remove);

    private static bool HasRowEvent(CompiledView view, UIComponentId componentId, string eventName)
    {
        CompiledUIEventAddress address = new(componentId, eventName);

        return view.Events.TryGet(address, out _) || view.Interactions.GetBySource(address).Count > 0;
    }

    /// <summary>
    /// Marks a host whose row template raises <c>remove</c>: the Delete key raises only a removal the application wired, and is the
    /// page's where none is.
    /// </summary>
    protected static void RenderRowsRemove(WebRenderContext context, IHtmlElementBuilder root)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);

        CompiledView view = context.ViewResolution.View;

        foreach (UIComponentSlot slot in context.Node.Slots)
        {
            if (slot.Kind is UIComponentSlotKind.Template or UIComponentSlotKind.TemplateVariant
                && HasRowEvent(view, slot.RootComponentId, EventNames.Remove))
            {
                _ = root.Attribute(WebAttributes.RowsRemove);
                return;
            }
        }
    }

    /// <summary>Whether rows can be chosen, and so announce their selection; several at once also marks the host multi-selectable.</summary>
    protected static bool RenderSelectableRole(WebRenderContext context, IHtmlElementBuilder root)
    {
        ArgumentNullException.ThrowIfNull(root);

        UISelectionMode? mode = ResolveSelectionMode(context);

        if (mode == UISelectionMode.Many)
            _ = root.Attribute("aria-multiselectable", "true");

        return mode is UISelectionMode.One or UISelectionMode.Many;
    }

    /// <summary>
    /// The row template of a composite is stamped, not rendered, so its abilities are written here under the slot's context; a
    /// non-built-in row template writes nothing.
    /// </summary>
    protected static void RenderStampedRowAbilities(WebRenderContext context, IHtmlElementBuilder row, object? item)
    {
        if (ForStampedSlot(context, row, item, TemplateNames.Row) is WebRenderContext rowContext)
        {
            ItemAbilitiesRenderer.RenderItemAbilities(rowContext, row);
            RenderTooltip(rowContext, row);
            RenderStampedContextMenu(rowContext, row);
        }
    }

    /// <summary>Writes the chosen keys onto the host — JSON, so a pushed list and a chosen one are the same text.</summary>
    protected static void RenderSelectedKeys(WebRenderContext context, IHtmlElementBuilder host)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(host);

        _ = host.Attribute(WebAttributes.ValueKind, WebValueKinds.SelectedKeys);
        _ = RenderProperty<IReadOnlyList<string>?>(context, host, ISelectableItemsComponent.SelectedKeysProperty, static (target, value) =>
        {
            if (value is { Count: > 0 })
                _ = target.Attribute(WebAttributes.SelectedKeys, JsonSerializer.Serialize(value));
        }, SelectedKeysOperations);
    }

    /// <summary>The keys a static render marks as chosen, read from whichever property the selection mode names.</summary>
    protected static HashSet<string> ResolveSelectedKeys(WebRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        HashSet<string> keys = [with(StringComparer.Ordinal)];

        UISelectionMode? mode = ResolveSelectionMode(context);

        if (mode == UISelectionMode.One)
        {
            _ = ResolveRenderValue(context, ISelectedKeyComponent.SelectedKeyProperty, out string? selectedKey, out _);

            if (!string.IsNullOrEmpty(selectedKey))
                _ = keys.Add(selectedKey);
        }
        else if (mode == UISelectionMode.Many)
        {
            _ = ResolveRenderValue(context, ISelectableItemsComponent.SelectedKeysProperty, out IReadOnlyList<string>? selectedKeys, out _);

            if (selectedKeys is not null)
                keys.UnionWith(selectedKeys);
        }

        return keys;
    }

    protected static UIItemsHostMode ResolveHostMode(WebRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _ = ResolveRenderValue(context, IItemsHostComponent.HostModeProperty, out UIItemsHostMode? hostMode, out _);

        return hostMode ?? UIItemsHostMode.Plain;
    }

    /// <summary>Names the mode on the host, the one place the client reads it; a plain host carries nothing.</summary>
    protected static void ApplyHostMode(IHtmlElementBuilder host, UIItemsHostMode hostMode)
    {
        ArgumentNullException.ThrowIfNull(host);

        if (hostMode == UIItemsHostMode.Virtualized)
            _ = host.Attribute(WebAttributes.HostMode, "virtualized");
        else if (hostMode == UIItemsHostMode.Windowed)
            _ = host.Attribute(WebAttributes.HostMode, "windowed");
    }

    /// <summary>The operation every host's horizontal mode carries, which a renderer whose mode does more starts its own list with.</summary>
    protected static WebDomOperation HostScrollXOperation { get; } = WebDomOperation.Class($"[{WebAttributes.ItemsHost}]", WebDomConverters.ScrollXClass);

    private static readonly WebDomOperation[] HostScrollXOperations = [HostScrollXOperation];
    private static readonly WebDomOperation[] HostScrollYOperations = [WebDomOperation.Class($"[{WebAttributes.ItemsHost}]", WebDomConverters.ScrollYClass)];
    private static readonly WebDomOperation[] HostScrollSnapOperations = [WebDomOperation.Class($"[{WebAttributes.ItemsHost}]", WebDomConverters.ScrollSnapClass)];
    private static readonly WebDomOperation[] HostScrollAnchorOperations = [WebDomOperation.Attribute(WebAttributes.ScrollAnchor, $"[{WebAttributes.ItemsHost}]")];
    private static readonly WebDomOperation[] HostScrollAnchorSmoothOperations = [WebDomOperation.ToggleAttribute(WebAttributes.ScrollAnchorSmooth, target: $"[{WebAttributes.ItemsHost}]", condition: WebValueCondition.IsTrue)];
    private static readonly WebDomOperation[] HostScrollFadeOperations = [WebDomOperation.ToggleAttribute(ScrollStyleRenderer.ScrollFadeAttribute, target: $"[{WebAttributes.ItemsHost}]", condition: WebValueCondition.IsTrue)];

    /// <summary>
    /// The <see cref="IScrollableComponent"/> block as classes and the anchor attribute on the scrolling host. A table whose root
    /// scrolls instead passes <paramref name="horizontalOperations"/>, a list starting with <see cref="HostScrollXOperation"/>.
    /// </summary>
    protected static void ApplyHostScroll(WebRenderContext context, IHtmlElementBuilder host, WebDomOperation[]? horizontalOperations = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(host);

        ScrollStyleRenderer.RenderScroll(context, host, horizontalOperations ?? HostScrollXOperations, HostScrollYOperations, HostScrollSnapOperations, HostScrollAnchorOperations, HostScrollFadeOperations, HostScrollAnchorSmoothOperations);
    }

    private static readonly WebDomOperation[] WindowPagedOperations = [WebDomOperation.ToggleAttribute(WebAttributes.WindowPaged, target: $"[{WebAttributes.ItemsHost}]", condition: WebValueCondition.IsTrue)];
    private static readonly WebDomOperation[] WindowAggregatesOperations = [WebDomOperation.Attribute(WebAttributes.WindowAggregates, $"[{WebAttributes.ItemsHost}]", WebDomConverters.WindowAggregatesAttribute)];
    private static readonly WindowValueRender WindowOffsetRender = new(WebAttributes.WindowOffset);
    private static readonly WindowValueRender WindowTotalRender = new(WebAttributes.WindowTotal);
    private static readonly WindowValueRender WindowMoreBeforeRender = new(WebAttributes.WindowMoreBefore);
    private static readonly WindowValueRender WindowMoreAfterRender = new(WebAttributes.WindowMoreAfter);
    private static readonly WindowValueRender WindowGroupBeforeRender = new(WebAttributes.WindowGroupBefore);

    /// <summary>Writes the window's size, offset and has-more flags onto a windowed host, and whether its window is a page.</summary>
    protected static void ApplyWindowProperties(WebRenderContext context, IHtmlElementBuilder host, UIItemsHostMode hostMode)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(host);

        if (hostMode != UIItemsHostMode.Windowed)
            return;

        _ = ResolveRenderValue(context, IItemsHostComponent.WindowSizeProperty, out int? windowSize, out _);

        _ = host.Attribute(WebAttributes.WindowSize, (windowSize ?? 0).ToString(CultureInfo.InvariantCulture));

        RenderWindowValue(context, host, IItemsHostComponent.WindowOffsetProperty, WindowOffsetRender);
        RenderWindowValue(context, host, IItemsHostComponent.WindowTotalCountProperty, WindowTotalRender);
        RenderWindowValue(context, host, IItemsHostComponent.WindowHasMoreBeforeProperty, WindowMoreBeforeRender);
        RenderWindowValue(context, host, IItemsHostComponent.WindowHasMoreAfterProperty, WindowMoreAfterRender);
        RenderWindowValue(context, host, IItemsHostComponent.WindowGroupBeforeProperty, WindowGroupBeforeRender);

        // A page: the scroll asks for nothing, and a pager or Page Up and Page Down ask by offset. Bindable, so it turns on and off live.
        _ = RenderProperty<bool?>(context, host, IItemsHostComponent.PagingProperty, static (target, value) =>
        {
            if (value == true)
                _ = target.Attribute(WebAttributes.WindowPaged);
        }, WindowPagedOperations);

        // The totals as JSON, in the wire's conventions; a live patch writes the same text through the client's own stringify.
        _ = RenderProperty<IReadOnlyDictionary<string, object>?>(context, host, IItemsHostComponent.WindowAggregatesProperty, static (target, value) =>
        {
            if (value is { Count: > 0 })
                _ = target.Attribute(WebAttributes.WindowAggregates, JsonSerializer.Serialize(value, UIWireJson.Options));
        }, WindowAggregatesOperations);
    }

    private static void RenderWindowValue(WebRenderContext context, IHtmlElementBuilder host, UIProperty property, WindowValueRender window)
        => _ = RenderProperty<object?>(context, host, property, window.Render, window.Operations);

    protected static void RenderTemplates(WebRenderContext context, IHtmlElementBuilder root)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);

        CompiledView view = context.ViewResolution.View;

        if (view.Graph.TryGetSlot(context.Node.ComponentId, UIComponentSlotKind.Template, out UIComponentSlot? defaultTemplate))
        {
            _ = root.Element("template", template =>
            {
                _ = template.Attribute(WebAttributes.Template, DefaultTemplateName);
                context.Renderer.RenderComponent(context.AsTemplate(template), defaultTemplate.RootComponentId);
            });
        }

        IReadOnlyList<UIComponentSlot> variants = view.Graph.GetSlots(context.Node.ComponentId, UIComponentSlotKind.TemplateVariant);

        for (var i = 0; i < variants.Count; i++)
        {
            UIComponentSlot variant = variants[i];

            if (string.IsNullOrWhiteSpace(variant.Key))
                continue;

            _ = root.Element("template", template =>
            {
                _ = template.Attribute(WebAttributes.Template, variant.Key);
                context.Renderer.RenderComponent(context.AsTemplate(template), variant.RootComponentId);
            });
        }

        if (view.Graph.TryGetSlot(context.Node.ComponentId, UIComponentSlotKind.EmptyTemplate, out UIComponentSlot? emptyTemplate))
        {
            _ = root.Element("template", template =>
            {
                _ = template.Attribute(WebAttributes.EmptyTemplate);
                context.Renderer.RenderComponent(context.AsTemplate(template), emptyTemplate.RootComponentId);
            });
        }

        if (view.Graph.TryGetSlot(context.Node.ComponentId, UIComponentSlotKind.GroupTemplate, out UIComponentSlot? groupTemplate))
        {
            _ = root.Element("template", template =>
            {
                _ = template.Attribute(WebAttributes.GroupTemplate);
                context.Renderer.RenderComponent(context.AsTemplate(template), groupTemplate.RootComponentId);
            });
        }
    }

    /// <summary>
    /// Marks an <see cref="IEmptyStateComponent"/>'s root while <c>ShowEmptyTemplate</c> is off, and as empty when its static render
    /// draws the empty placeholder; the one shared stylesheet rule (<c>.ui-empty-state-host()</c>) hides the placeholder under it and
    /// collapses the root when it takes no drops, so a bound flag turned on shows it again.
    /// </summary>
    protected static void RenderEmptyStateSwitch(WebRenderContext context, IHtmlElementBuilder root)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);

        RenderFlagAttribute(context, root, IEmptyStateComponent.ShowEmptyTemplateProperty, NoEmptyAttribute, WebValueCondition.IsFalse);

        if (HasDropHandler(context.ViewResolution.View, context.Node.ComponentId))
            _ = root.Attribute(DropTargetAttribute);

        (IReadOnlyList<object?> items, var isBound) = ResolveItems(context);

        if (!isBound && items.Count == 0 && context.ViewResolution.View.Graph.TryGetSlot(context.Node.ComponentId, UIComponentSlotKind.EmptyTemplate, out _))
            _ = root.Attribute(WebAttributes.ItemsEmpty);
    }

    private static bool HasDropHandler(CompiledView view, UIComponentId componentId)
    {
        foreach (CompiledUIEvent entry in view.Events.GetByComponent(componentId))
        {
            if (entry.Address.EventName.StartsWith(EventNames.DropPrefix, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    /// <summary>Renders the empty-state content directly into an items host, and marks the host as showing it.</summary>
    protected static void RenderEmptyPlaceholder(WebRenderContext context, IHtmlElementBuilder host)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(host);

        CompiledView view = context.ViewResolution.View;

        if (!view.Graph.TryGetSlot(context.Node.ComponentId, UIComponentSlotKind.EmptyTemplate, out UIComponentSlot? slot))
            return;

        // On the host, since the stylesheet may not look down from it (no `:has()`): the empty state there takes the host's whole box.
        _ = host.Attribute(WebAttributes.ItemsEmpty);
        _ = host.Element("div", placeholder =>
        {
            _ = placeholder.Attribute(WebAttributes.EmptyPlaceholder);
            context.Renderer.RenderComponent(context.ForHtml(placeholder), slot.RootComponentId);
        });
    }

    /// <summary>
    /// Registers the template metadata a client-rendered bound item is rebuilt from: wrapper and composite, the role a wrapper carries,
    /// and whether a row says whether it is chosen.
    /// </summary>
    protected static void RegisterItemsTemplateMetadata(WebRenderContext context, string? itemWrapperElementName = null, string? itemWrapperClassName = null, WebRenderItemsCompositeMetadata? composite = null, string? rowDecorator = null, string? itemWrapperRole = null, bool announcesSelection = false)
    {
        ArgumentNullException.ThrowIfNull(context);

        var templateKeyPropertyName = context.ViewResolution.View.State.GetStaticString(context.Node.ComponentId, ITemplatedComponent.TemplateKeyPropertyProperty);
        var fallbackTemplateKey = context.ViewResolution.View.State.GetStaticString(context.Node.ComponentId, ITemplatedComponent.FallbackTemplateKeyProperty);

        context.Metadata.RegisterItemsTemplate(context.Node.ComponentId, templateKeyPropertyName, fallbackTemplateKey, itemWrapperElementName, itemWrapperClassName, composite, rowDecorator, itemWrapperRole, announcesSelection);
    }

    /// <summary>Registers filter/sort metadata from a static <c>ItemsView</c>; a bound one arrives as a live update instead.</summary>
    protected static void RegisterItemsFilterSortMetadata(WebRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        CompiledView view = context.ViewResolution.View;

        if (view.State.TryGetValue(context.Node.ComponentId, IItemsComponent.ItemsViewProperty, out CompiledUIPropertyValue? propertyValue) &&
            propertyValue is { IsBind: false, Value: CompiledUIItemsView itemsView })
        {
            context.Metadata.RegisterItemsFilterSort(context.Node.ComponentId, itemsView);
        }
    }

    private static readonly WebDomOperation[] DragHandlePlacementOperations = [WebDomOperation.Class(converter: WebDomConverters.DragHandlePlacementClass)];

    /// <summary>
    /// What an <see cref="IDraggableRowsComponent"/>'s root says of its rows' moves: draggable, by the grip alone, and where the grip
    /// stands, as <c>ui-drag-handle--start</c> or <c>--end</c> — a bound one moving it live, since the stylesheet alone places the grip.
    /// </summary>
    protected static void RenderDraggableRows(WebRenderContext context, IHtmlElementBuilder root)
    {
        RenderFlagAttribute(context, root, IDraggableItemsComponent.DraggableProperty, WebAttributes.RowsDraggable);
        RenderFlagAttribute(context, root, IDraggableRowsComponent.DragHandleProperty, WebAttributes.RowsDragHandle);

        _ = RenderProperty<UIDragHandlePlacement?>(context, root, IDraggableRowsComponent.DragHandlePlacementProperty, static (target, value) =>
        {
            if (value is UIDragHandlePlacement placement)
                _ = target.Class(WebClassNames.DragHandlePlacement(placement));
        }, DragHandlePlacementOperations);
    }

    /// <summary>
    /// What an <see cref="IDragSourceComponent"/>'s root says of its rows leaving it: the kind they are offered as, what a drop may do
    /// with them, and the id a drop names it by.
    /// </summary>
    protected static void RenderDragSource(WebRenderContext context, IHtmlElementBuilder root)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);

        var kind = ReadRenderValue<string?>(context, IDragSourceComponent.DragKindProperty, null);

        if (string.IsNullOrEmpty(kind))
            return;

        UIDragEffects effects = ReadRenderValue<UIDragEffects?>(context, IDragSourceComponent.DragEffectsProperty, null) ?? UIDragEffects.All;

        if (effects == UIDragEffects.None)
            return;

        _ = root.Attribute(WebAttributes.DragKind, kind);
        _ = root.Attribute(WebAttributes.DragEffects, effects switch
        {
            UIDragEffects.Move => "move",
            UIDragEffects.Copy => "copy",
            _ => "move copy"
        });

        if (context.Node.HasAuthoredId)
            _ = root.Attribute(WebAttributes.DragSource, context.Node.AuthoringId);
    }

    /// <summary>
    /// Whether an <see cref="IDraggableRowsComponent"/>'s rows carry the grip they are dragged by (<see cref="RenderRowGrip"/>): a row
    /// drag or cross-host drag source together with a handle. The stylesheet shows it only while both say so.
    /// </summary>
    protected static bool DrawsRowGrip(WebRenderContext context)
        => (MayBeTrue(context, IDraggableItemsComponent.DraggableProperty) || HasDragSource(context))
            && MayBeTrue(context, IDraggableRowsComponent.DragHandleProperty);

    private static bool HasDragSource(WebRenderContext context)
        => !string.IsNullOrEmpty(ReadRenderValue<string?>(context, IDragSourceComponent.DragKindProperty, null))
            && (ReadRenderValue<UIDragEffects?>(context, IDragSourceComponent.DragEffectsProperty, null) ?? UIDragEffects.All) != UIDragEffects.None;

    /// <summary>Draws the sibling vertical ground-fade overlay (<c>mixins/scroll-fade.less</c>) when <see cref="IScrollableComponent.ScrollFade"/> is set, bound, or targeted by an interaction.</summary>
    protected static void RenderScrollFadeOverlay(WebRenderContext context, IHtmlElementBuilder parent, string className)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentException.ThrowIfNullOrWhiteSpace(className);

        if (DrawsScrollFade(context))
            _ = parent.Element("div", fade => _ = fade.Class(className).Attribute("aria-hidden", "true"));
    }

    private static bool DrawsScrollFade(WebRenderContext context)
    {
        UIPropertyAddress address = new(context.Node.ComponentId, IScrollableComponent.ScrollFadeProperty);

        return MayBeTrue(context, IScrollableComponent.ScrollFadeProperty)
            || context.ViewResolution.View.Interactions.GetByTarget(address).Count > 0
            || context.Metadata.IsExposed(address);
    }

    private static bool MayBeTrue(WebRenderContext context, UIProperty property)
        => ResolveRenderValue(context, property, out bool? value, out _) == WebRenderValueKind.Binding || value == true;

    /// <summary>
    /// The grip a row is dragged by (<c>DragHandle</c>): the one part a press drags the row by, the pointer's alone and hidden from a
    /// reader, who moves the row by Alt+Up and Alt+Down; not focusable, so a press on it focuses the host, whose cursor the engine puts
    /// on the row. Hidden, it is no child of a table's row either. <c>row-grip.ts</c> gives a row the client builds the same one, through
    /// <see cref="RowGripDecorator"/>.
    /// </summary>
    protected static void RenderRowGrip(WebRenderContext context, IHtmlElementBuilder row)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(row);

        _ = row.Element("span", grip =>
        {
            _ = grip.Class(WebClassNames.RowGrip);
            _ = grip.Attribute("aria-hidden", "true");
        });
    }

    /// <summary>Whether the composite's <c>row</c> template slot requests an always-visible trailing <c>⋮</c> button (<see cref="IContextMenuButtonComponent.ShowContextMenuButton"/>).</summary>
    protected static bool DrawsRowContextMenuButton(WebRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        CompiledView view = context.ViewResolution.View;

        return view.Graph.TryGetSlot(context.Node.ComponentId, UIComponentSlotKind.TemplateVariant, out UIComponentSlot? rowSlot, TemplateNames.Row)
            && view.State.TryGetValue(rowSlot.RootComponentId, IContextMenuButtonComponent.ShowContextMenuButtonProperty, out CompiledUIPropertyValue? value)
            && value?.Value is true;
    }

    /// <summary>Renders the trailing <c>⋮</c> button of a composite row whose <c>row</c> template turns <c>ShowContextMenuButton</c> on.</summary>
    protected static void RenderRowContextMenuButton(WebRenderContext context, IHtmlElementBuilder row)
        => RenderContextMenuTriggerButton(context, row, WebClassNames.RowMore);

    /// <summary>Joins the active client row decorators for a composite row (<see cref="RowGripDecorator"/>, <see cref="RowMoreDecorator"/>).</summary>
    protected static string? CombineRowDecorators(bool grip, bool more)
        => grip && more ? $"{RowGripDecorator} {RowMoreDecorator}" : grip ? RowGripDecorator : more ? RowMoreDecorator : null;

    /// <summary>
    /// The inner element the items go in, not the root, since the client resolves it with <c>querySelector</c>, which searches
    /// descendants only. A bound list leaves it empty; an empty static one shows the placeholder.
    /// </summary>
    protected static void RenderItemsHost(WebRenderContext context, IHtmlElementBuilder root, string hostClassName, IReadOnlyList<object?> items, bool isBound, string itemClassName, Action<IHtmlElementBuilder>? configureHost = null, string itemElementName = "div", Action<IHtmlElementBuilder, object?, int>? decorateItem = null, Action<IHtmlElementBuilder, object?, int>? appendItem = null, Action<IHtmlElementBuilder>? renderItems = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(items);

        _ = root.Element("div", host =>
        {
            _ = host.Class(hostClassName);
            _ = host.Attribute(WebAttributes.ItemsHost);

            // Host properties apply either way; only the item content waits for the client.
            configureHost?.Invoke(host);

            if (isBound)
                return;

            if (items.Count == 0)
            {
                RenderEmptyPlaceholder(context, host);
                return;
            }

            // A host with rows of its own shape — a composite's, a virtualized host's first paint — draws them itself.
            if (renderItems is not null)
                renderItems(host);
            else
                RenderItemList(context, host, items, itemClassName, itemElementName, decorateItem, appendItem);
        });
    }

    /// <summary>
    /// Renders a resolved item list, bucketed into group sections when a group template is configured. With a limit, only the
    /// first rows render, ungrouped, with every value published for the client to draw the rest.
    /// </summary>
    protected static void RenderItemList(WebRenderContext context, IHtmlElementBuilder host, IReadOnlyList<object?> items, string itemClassName, string itemElementName = "div", Action<IHtmlElementBuilder, object?, int>? decorateItem = null, Action<IHtmlElementBuilder, object?, int>? appendItem = null, int? limit = null, bool publishValues = false)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentException.ThrowIfNullOrWhiteSpace(itemClassName);

        CompiledView view = context.ViewResolution.View;

        // Grouping needs both halves: a declared group template and items that actually carry a group.
        var isGrouped = limit is null &&
            view.Graph.TryGetSlot(context.Node.ComponentId, UIComponentSlotKind.GroupTemplate, out _) &&
            ContainsGroupedItem(items);

        RegisterServerRenderedItemValues(context, items, isGrouped, publishValues);

        if (isGrouped && ResolveHostMode(context) == UIItemsHostMode.Windowed)
        {
            RenderGroupRuns(context, host, items, itemClassName, itemElementName, decorateItem, appendItem);
            return;
        }

        if (!isGrouped)
        {
            var count = limit is int max && max < items.Count ? max : items.Count;

            for (var i = 0; i < count; i++)
                RenderItem(context, host, items[i], i, itemClassName, itemElementName, decorateItem, appendItem);

            return;
        }

        List<string> order = [];
        Dictionary<string, List<int>> buckets = [with(StringComparer.Ordinal)];

        for (var i = 0; i < items.Count; i++)
        {
            var key = items[i] is IBindableGroup group ? group.Group ?? string.Empty : string.Empty;

            if (!buckets.TryGetValue(key, out List<int>? indexes))
            {
                indexes = [];
                buckets.Add(key, indexes);
                order.Add(key);
            }

            indexes.Add(i);
        }

        // The items without a group are a bucket with no header: a rule with an empty label would only be a stray line.
        for (var b = 0; b < order.Count; b++)
        {
            var key = order[b];
            List<int> indexes = buckets[key];
            var headed = key.Length > 0;
            var nextHeaded = b + 1 < order.Count && order[b + 1].Length > 0;

            if (headed)
                RenderGroupHeader(context, host, items[indexes[0]]);

            for (var j = 0; j < indexes.Count; j++)
            {
                var index = indexes[j];

                RenderItem(context, host, items[index], index, itemClassName, itemElementName, decorateItem, appendItem, groupStart: headed && j == 0, groupEnd: nextHeaded && j == indexes.Count - 1);
            }
        }
    }

    /// <summary>
    /// A window's rows in the source's order, a header over each row whose group differs from the row before it: its boundaries run
    /// past the window, so it is never bucketed, and its first row is measured against the item before the window, as the source
    /// reports it.
    /// </summary>
    private static void RenderGroupRuns(WebRenderContext context, IHtmlElementBuilder host, IReadOnlyList<object?> items, string itemClassName, string itemElementName, Action<IHtmlElementBuilder, object?, int>? decorateItem, Action<IHtmlElementBuilder, object?, int>? appendItem)
    {
        _ = ResolveRenderValue(context, IItemsHostComponent.WindowGroupBeforeProperty, out string? previous, out _);

        for (var i = 0; i < items.Count; i++)
        {
            var group = items[i] is IBindableGroup grouped ? grouped.Group ?? string.Empty : string.Empty;
            var startsGroup = group.Length > 0 && !string.Equals(group, previous, StringComparison.Ordinal);
            var nextGroup = i + 1 < items.Count && items[i + 1] is IBindableGroup next ? next.Group ?? string.Empty : string.Empty;
            var endsGroup = nextGroup.Length > 0 && !string.Equals(nextGroup, group, StringComparison.Ordinal);

            if (startsGroup)
                RenderGroupHeader(context, host, items[i]);

            previous = group;
            RenderItem(context, host, items[i], i, itemClassName, itemElementName, decorateItem, appendItem, groupStart: startsGroup, groupEnd: endsGroup);
        }
    }

    private static bool ContainsGroupedItem(IReadOnlyList<object?> items)
    {
        for (var i = 0; i < items.Count; i++)
        {
            if (items[i] is IBindableGroup { Group.Length: > 0 })
                return true;
        }

        return false;
    }

    /// <summary>Publishes the values behind a server-rendered item list, when grouping, filter/sort rules or the host itself will read them.</summary>
    protected static void RegisterServerRenderedItemValues(WebRenderContext context, IReadOnlyList<object?> items, bool isGrouped = false, bool always = false)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(items);

        if (items.Count == 0 || IsSessionItems(context) || (!always && !isGrouped && !HasItemsViewRules(context)))
            return;

        List<WebRenderItemValue> values = [with(items.Count)];
        UIItemProjection projection = context.ViewResolution.View.ItemProjections.For(context.Node.ComponentId);

        for (var i = 0; i < items.Count; i++)
        {
            if (items[i] is IBindableItem bindableItem && !string.IsNullOrWhiteSpace(bindableItem.Id))
                values.Add(new WebRenderItemValue { Key = bindableItem.Id, Item = items[i], Projection = projection });
        }

        // Addressed by the rows the host stands in: a list inside every row of another is one host per row, each with its own values.
        context.Metadata.RegisterItemValues(new UIComponentAddress(context.Node.ComponentId, ResolveDynamicParameters(context)), values);
    }

    /// <summary>
    /// Whether these rows are the session's own — a collection on the controller — which the change set already carries, so metadata
    /// skips them. A list bound into an author-declared row is not: nothing but the metadata brings its values.
    /// </summary>
    private static bool IsSessionItems(WebRenderContext context)
    {
        CompiledView view = context.ViewResolution.View;

        if (context.Values is null
            || !view.State.TryGetValue(context.Node.ComponentId, IItemsComponent.ItemsProperty, out CompiledUIPropertyValue? propertyValue)
            || propertyValue is not { IsBind: true, BindingId: UIBindingId bindingId })
        {
            return false;
        }

        CompiledUIBinding binding = view.Bindings.GetRequired(bindingId);

        return view.Sources.GetRequired(binding.SourceId).Kind == CompiledUIBindingSourceKind.Controller;
    }

    private static bool HasItemsViewRules(WebRenderContext context)
    {
        CompiledView view = context.ViewResolution.View;

        if (!view.State.TryGetValue(context.Node.ComponentId, IItemsComponent.ItemsViewProperty, out CompiledUIPropertyValue? propertyValue) || propertyValue is null)
            return false;

        if (propertyValue.IsBind)
            return true;

        return propertyValue.Value is CompiledUIItemsView itemsView && (itemsView.Filters.Length != 0 || itemsView.Sorts.Length != 0);
    }

    protected static void RenderItem(WebRenderContext context, IHtmlElementBuilder host, object? item, int index, string itemClassName, string itemElementName = "div", Action<IHtmlElementBuilder, object?, int>? decorateItem = null, Action<IHtmlElementBuilder, object?, int>? appendItem = null)
        => RenderItem(context, host, item, index, itemClassName, itemElementName, decorateItem, appendItem, groupStart: false, groupEnd: false);

    private static void RenderItem(WebRenderContext context, IHtmlElementBuilder host, object? item, int index, string itemClassName, string itemElementName, Action<IHtmlElementBuilder, object?, int>? decorateItem, Action<IHtmlElementBuilder, object?, int>? appendItem, bool groupStart, bool groupEnd)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(item);
        ArgumentException.ThrowIfNullOrWhiteSpace(itemClassName);
        ArgumentException.ThrowIfNullOrWhiteSpace(itemElementName);

        if (!TryResolveItemTemplate(context, item, out UIComponentSlot? slot))
            return;

        UIDynamicParameterScope parameter = CreateParameterScope(slot.RootComponentId, item);
        UIDynamicParameterScope[] parameters = context.Parameters.Count == 0 ? [parameter] : [.. context.Parameters, parameter];

        _ = host.Element(itemElementName, itemRoot =>
        {
            _ = itemRoot.Class(itemClassName);
            ApplyItemParameterAttributes(itemRoot, parameter, item);

            if (groupStart)
                _ = itemRoot.Attribute(WebAttributes.GroupStart);

            if (groupEnd)
                _ = itemRoot.Attribute(WebAttributes.GroupEnd);

            decorateItem?.Invoke(itemRoot, item, index);

            WebRenderContext itemContext = context.WithParameters(parameters, itemRoot);
            context.Renderer.RenderComponent(itemContext, slot.RootComponentId);
            MarkRowIdle(itemContext, itemRoot, slot.RootComponentId);

            if (itemClassName == WebClassNames.ItemsViewItem)
                MarkRowClick(itemContext, itemRoot, slot.RootComponentId);

            appendItem?.Invoke(itemRoot, item, index);
        });
    }

    /// <summary>
    /// Marks the row a template root stands in (<see cref="WebAttributes.RowIdle"/>) when the root renders disabled or loading, by the
    /// values its own render read; the client keeps the mark from then on.
    /// </summary>
    private static void MarkRowIdle(WebRenderContext itemContext, IHtmlElementBuilder row, UIComponentId rootComponentId)
    {
        CompiledView view = itemContext.ViewResolution.View;
        var hasEnabled = view.State.TryGetValue(rootComponentId, IVisualComponent.EnabledProperty, out _)
            || view.Interactions.TryGetFirstPaintValue(new UIPropertyAddress(rootComponentId, IVisualComponent.EnabledProperty), out _);
        var hasLoading = view.State.TryGetValue(rootComponentId, IVisualComponent.LoadingProperty, out _)
            || view.Interactions.TryGetFirstPaintValue(new UIPropertyAddress(rootComponentId, IVisualComponent.LoadingProperty), out _);

        if (!hasEnabled && !hasLoading)
            return;

        WebRenderContext rootContext = RowRootContext(itemContext, row, rootComponentId);

        if ((hasEnabled && ResolveRenderValue(rootContext, IVisualComponent.EnabledProperty, out bool? enabled, out _) != WebRenderValueKind.Missing && enabled == false)
            || (hasLoading && ResolveRenderValue(rootContext, IVisualComponent.LoadingProperty, out bool? loading, out _) != WebRenderValueKind.Missing && loading == true))
        {
            _ = row.Attribute(WebAttributes.RowIdle);
        }
    }

    /// <summary>The context a row's template root renders its own properties under: its node, the item's parameter, the row.</summary>
    private static WebRenderContext RowRootContext(WebRenderContext itemContext, IHtmlElementBuilder row, UIComponentId rootComponentId)
        => itemContext.ForNode(itemContext.ViewResolution.View.Graph.GetRequired(rootComponentId), row);

    private static void MarkRowClick(WebRenderContext itemContext, IHtmlElementBuilder row, UIComponentId rootComponentId)
    {
        if (RaisesRowClick(itemContext.ViewResolution.View, rootComponentId, itemContext.Parameters))
            _ = row.Attribute(WebAttributes.RowClick);
    }

    private static bool RaisesRowClick(CompiledView view, UIComponentId componentId, IReadOnlyList<UIDynamicParameterScope> parameters)
    {
        CompiledUIEventAddress address = new(componentId, EventNames.Click);

        if (view.Events.TryGet(address, out _))
            return true;

        IReadOnlyList<CompiledUIInteraction> interactions = view.Interactions.GetBySource(address);

        for (var i = 0; i < interactions.Count; i++)
        {
            if (MatchesRowKey(interactions[i].RowKey, parameters))
                return true;
        }

        return false;
    }

    private static bool MatchesRowKey(string? rowKey, IReadOnlyList<UIDynamicParameterScope> parameters)
    {
        if (rowKey is null)
            return true;

        for (var i = 0; i < parameters.Count; i++)
        {
            if (string.Equals(parameters[i].Key, rowKey, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    /// <summary>
    /// A property of the template root an item's row renders, as that render reads it: for a mark a list writes on the row or itself from
    /// what its rows' roots hold. The default where the item has no template.
    /// </summary>
    protected static T? ReadItemRootValue<T>(WebRenderContext context, IHtmlElementBuilder row, object? item, UIProperty property)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(row);

        if (item is null || !TryResolveItemTemplate(context, item, out UIComponentSlot? slot))
            return default;

        UIDynamicParameterScope parameter = CreateParameterScope(slot.RootComponentId, item);
        WebRenderContext rootContext = RowRootContext(context.WithParameters([.. context.Parameters, parameter]), row, slot.RootComponentId);

        _ = ResolveRenderValue(rootContext, property, out T? value, out _);

        return value;
    }

    /// <summary>Whether <paramref name="item"/> renders a visible, enabled, selectable row on the first paint.</summary>
    protected static bool IsItemSelectable(WebRenderContext context, IHtmlElementBuilder row, object? item)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(row);

        if (item is null)
            return false;

        if (item is IItemAbilitiesModel abilities && abilities.CanSelect == false)
            return false;

        if (!TryResolveItemTemplate(context, item, out UIComponentSlot? slot))
            return false;

        UIDynamicParameterScope parameter = CreateParameterScope(slot.RootComponentId, item);
        IReadOnlyList<UIDynamicParameterScope> parameters = context.Parameters.Count == 0 ? [parameter] : [.. context.Parameters, parameter];
        WebRenderContext rootContext = RowRootContext(context.WithParameters(parameters), row, slot.RootComponentId);

        _ = ResolveRenderValue(rootContext, IVisualComponent.EnabledProperty, out bool? enabled, out _);
        _ = ResolveRenderValue(rootContext, IVisualComponent.LoadingProperty, out bool? loading, out _);
        _ = ResolveRenderValue(rootContext, IItemAbilitiesComponent.CanSelectProperty, out bool? canSelect, out _);
        _ = ResolveRenderValue(rootContext, IVisualComponent.VisibilityProperty, out UIResponsive<UIVisibility>? visibility, out _);

        return enabled != false
            && loading != true
            && canSelect != false
            && (visibility is not UIResponsive<UIVisibility> tierVisibility || tierVisibility.Base == UIVisibility.Visible);
    }

    // Headers are attribute-marked siblings, not containers: the client re-groups after every change and can then
    // re-place a header without moving the items.
    private static void RenderGroupHeader(WebRenderContext context, IHtmlElementBuilder host, object? anchorItem)
    {
        CompiledView view = context.ViewResolution.View;

        if (!view.Graph.TryGetSlot(context.Node.ComponentId, UIComponentSlotKind.GroupTemplate, out UIComponentSlot? slot))
            return;

        UIDynamicParameterScope parameter = CreateParameterScope(slot.RootComponentId, anchorItem);
        WebRenderContext headerContext = context.WithParameters([.. context.Parameters, parameter]);

        _ = host.Element("div", headerRoot =>
        {
            _ = headerRoot.Attribute(WebAttributes.GroupHeader);
            // The header's components stand in the item it is drawn from: a command in it reads that item's key and group.
            _ = headerRoot.Attribute(WebAttributes.GroupAnchor, parameter.Key);
            context.Renderer.RenderComponent(headerContext.ForHtml(headerRoot), slot.RootComponentId);
        });
    }

    /// <summary>Draws one item through its own template outside the list, as a picture: no key, no ids, nothing registered.</summary>
    protected static void RenderPresentationItem(WebRenderContext context, IHtmlElementBuilder host, object? item)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(host);

        if (item is null || !TryResolveItemTemplate(context, item, out UIComponentSlot? slot))
            return;

        UIDynamicParameterScope parameter = CreateParameterScope(slot.RootComponentId, item);
        WebRenderContext itemContext = context.WithParameters([.. context.Parameters, parameter]);

        context.Renderer.RenderComponent(itemContext.AsPresentationCopy(host), slot.RootComponentId);
    }

    /// <summary>Renders a fixed, named template-variant slot for an item; a no-op if that variant is not configured.</summary>
    protected static void RenderNamedTemplateSlot(WebRenderContext context, IHtmlElementBuilder host, object? item, string variantKey, string itemClassName, string? variantKeyPropertyName = null, string? role = null, IReadOnlyDictionary<string, string>? attributes = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(item);
        ArgumentException.ThrowIfNullOrWhiteSpace(variantKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(itemClassName);

        CompiledView view = context.ViewResolution.View;

        // A typed variant the item names first, the slot's own variant otherwise — the same fallback the client's composite renderer makes.
        var worn = ItemTemplateSelection.ResolveCompositeVariant(view.Graph, context.Node.ComponentId, variantKey, variantKeyPropertyName, item);

        if (!view.Graph.TryGetSlot(context.Node.ComponentId, UIComponentSlotKind.TemplateVariant, out UIComponentSlot? slot, worn))
            return;

        UIDynamicParameterScope parameter = CreateParameterScope(slot.RootComponentId, item);
        UIDynamicParameterScope[] parameters = context.Parameters.Count == 0 ? [parameter] : [.. context.Parameters, parameter];
        WebRenderContext? renderedContext = null;

        _ = host.Element("div", slotRoot =>
        {
            _ = slotRoot.Class(itemClassName);

            if (role is not null)
                _ = slotRoot.Attribute("role", role);

            if (attributes is not null)
            {
                foreach (KeyValuePair<string, string> attribute in attributes)
                    _ = slotRoot.Attribute(attribute.Key, attribute.Value);
            }

            ApplyItemParameterAttributes(slotRoot, parameter, item);

            renderedContext = context.WithParameters(parameters, slotRoot);
            context.Renderer.RenderComponent(renderedContext, slot.RootComponentId);
        });

        // The slot's wrapper stands in the row: its root is the row's grandchild, which idles the row as a child root does.
        MarkRowIdle(renderedContext!, host, slot.RootComponentId);
    }

    /// <summary>
    /// The context a stamped slot's properties render under (its node, the item's parameter, the stamped element), for properties
    /// a stamped row carries that its template renderer never wrote; null when there's no such slot.
    /// </summary>
    protected static WebRenderContext? ForStampedSlot(WebRenderContext context, IHtmlElementBuilder existingRoot, object? item, string variantKey)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(existingRoot);
        ArgumentNullException.ThrowIfNull(item);
        ArgumentException.ThrowIfNullOrWhiteSpace(variantKey);

        CompiledView view = context.ViewResolution.View;

        if (!view.Graph.TryGetSlot(context.Node.ComponentId, UIComponentSlotKind.TemplateVariant, out UIComponentSlot? slot, variantKey))
            return null;

        UIComponentNode node = view.Graph.GetRequired(slot.RootComponentId);
        UIDynamicParameterScope parameter = CreateParameterScope(slot.RootComponentId, item);

        return context.WithParameters([.. context.Parameters, parameter]).ForNode(node, existingRoot);
    }

    /// <summary>Makes an already-rendered element the DOM host for a named template variant, instead of wrapping it in a new one.</summary>
    protected static void StampTemplateSlotAsHost(WebRenderContext context, IHtmlElementBuilder existingRoot, object? item, string variantKey)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(existingRoot);
        ArgumentNullException.ThrowIfNull(item);
        ArgumentException.ThrowIfNullOrWhiteSpace(variantKey);

        if (ForStampedSlot(context, existingRoot, item, variantKey) is not WebRenderContext slotContext)
            return;

        StampComponent(slotContext, existingRoot);

        // A stamped element sets no `--ui-align-*` of its own, so it would inherit the owning list's alignment;
        // stretch is the only value that leaves the item's own layout alone.
        _ = existingRoot.Style("align-self", "stretch");
        _ = existingRoot.Style("justify-self", "stretch");

        ApplyItemParameterAttributes(existingRoot, slotContext.Parameters[^1], item);
        MarkRowClick(slotContext, existingRoot, slotContext.Node.ComponentId);
    }

    private static void ApplyItemParameterAttributes(IHtmlElementBuilder itemRoot, UIDynamicParameterScope parameter, object? item)
    {
        _ = itemRoot.Attribute(WebAttributes.Key, parameter.Key);

        if (item is IBindableGroup group && group.Group is not null)
            _ = itemRoot.Attribute(WebAttributes.Group, group.Group);

        if (item is IItemAbilitiesModel abilities)
            ItemAbilitiesRenderer.RenderItemAbilities(itemRoot, abilities);
    }

    private static bool TryResolveItemTemplate(WebRenderContext context, object? item, [NotNullWhen(true)] out UIComponentSlot? slot)
    {
        CompiledView view = context.ViewResolution.View;
        UIComponentId hostId = context.Node.ComponentId;

        return ItemTemplateSelection.TryResolveSlot(view.Graph, hostId, view.State.GetStaticString(hostId, ITemplatedComponent.TemplateKeyPropertyProperty), view.State.GetStaticString(hostId, ITemplatedComponent.FallbackTemplateKeyProperty), item, out slot);
    }

    /// <summary>Builds the addressing scope for one rendered item; refuses an item that carries no key.</summary>
    private static UIDynamicParameterScope CreateParameterScope(UIComponentId componentId, object? item)
    {
        if (item is not IBindableItem bindableItem)
        {
            throw new InvalidOperationException(
                $"Item of type '{item?.GetType().Name ?? "null"}' does not implement '{nameof(IBindableItem)}' and cannot be " +
                "addressed. Implement it on the item type, or wrap a plain value in 'UIValueItem<T>' " +
                "('UIOptionValue<T>' for Select/Search/RadioGroup).");
        }

        if (string.IsNullOrWhiteSpace(bindableItem.Id))
            throw new InvalidOperationException($"Item of type '{item.GetType().Name}' has no '{nameof(IBindableItem.Id)}'.");

        return new UIDynamicParameterScope(componentId, bindableItem.Id, item);
    }

    /// <summary>A window value's first paint and its one operation, built once per attribute rather than per host.</summary>
    private sealed class WindowValueRender(string attribute)
    {
        public Action<IHtmlElementBuilder, object?> Render { get; } = (target, value) =>
        {
            // Lowercase for a bool, matching what a live patch writes through JavaScript's String().
            if (value is bool flag)
                _ = target.Attribute(attribute, flag ? "true" : "false");
            else if (value is not null)
                _ = target.Attribute(attribute, Convert.ToString(value, CultureInfo.InvariantCulture) ?? "");
        };

        public WebDomOperation[] Operations { get; } = [WebDomOperation.Attribute(attribute, $"[{WebAttributes.ItemsHost}]")];
    }
}
