using System;
using System.Collections.Generic;
using NE.Standard.UI.Authoring.BuiltIns.Models;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Web.Abstractions.Html;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using NE.Standard.UI.Web.Renderers.Foundation;

namespace NE.Standard.UI.Web.Renderers.Contents;

/// <summary>Renders a row per item, each with the three fixed named slots key, value and action.</summary>
public sealed class KeyValueActionComponentRenderer : ItemsCollectionRendererBase
{
    private const string RowClassName = WebClassNames.KeyValueActionRow;
    private const string KeyClassName = "ui-key-value-action__key";
    private const string ValueClassName = WebClassNames.KeyValueActionValue;
    private const string ActionClassName = WebClassNames.KeyValueActionAction;
    private const string ValueInputClassName = WebClassNames.KeyValueActionValueInput;
    private const string EditActionClassName = WebClassNames.KeyValueActionEditAction;
    private const string EditableClassName = WebClassNames.KeyValueActionEditable;

    // A list whose rows hold controls of their own, as an items view's such rows are: a list of items, not a listbox of options.
    private const string RowRole = "listitem";

    // The client mirror of RenderRow below; hoisted rather than built per render (CA1861).
    private static readonly WebRenderItemsCompositeMetadata CompositeItem = new()
    {
        ItemClassName = RowClassName,
        ItemRole = RowRole,
        HostSlotVariantKey = TemplateNames.Row,
        Slots =
        [
            new WebRenderItemsCompositeSlotMetadata { VariantKey = TemplateNames.Key, WrapperClassName = KeyClassName },
            new WebRenderItemsCompositeSlotMetadata { VariantKey = TemplateNames.Value, WrapperClassName = ValueClassName },
            new WebRenderItemsCompositeSlotMetadata { VariantKey = TemplateNames.Action, WrapperClassName = ActionClassName }
        ]
    };

    // An editable row: the same three, plus the value's input and the action's pair, each laid into its own cell; the input's
    // slot takes a typed variant the row names.
    private static readonly WebRenderItemsCompositeMetadata EditableCompositeItem = new()
    {
        ItemClassName = RowClassName,
        ItemRole = RowRole,
        HostSlotVariantKey = TemplateNames.Row,
        Slots =
        [
            new WebRenderItemsCompositeSlotMetadata { VariantKey = TemplateNames.Key, WrapperClassName = KeyClassName },
            new WebRenderItemsCompositeSlotMetadata { VariantKey = TemplateNames.Value, WrapperClassName = ValueClassName },
            new WebRenderItemsCompositeSlotMetadata { VariantKey = TemplateNames.ValueInput, WrapperClassName = ValueInputClassName, VariantKeyPropertyName = nameof(IKeyValueActionModel.InputTemplate) },
            new WebRenderItemsCompositeSlotMetadata { VariantKey = TemplateNames.Action, WrapperClassName = ActionClassName },
            new WebRenderItemsCompositeSlotMetadata { VariantKey = TemplateNames.EditAction, WrapperClassName = EditActionClassName }
        ]
    };

    public override string ComponentTypeKey => KeyValueActionComponent.ComponentTypeKey;

    protected override string ClassName => WebClassNames.KeyValueAction;

    protected override void RenderComponent(WebRenderContext context, IHtmlElementBuilder root)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(root);

        OverflowStyleRenderer.RenderOverflow(context, root);

        // A row host as a table is: the root is the one Tab stop and names the keyboard's row, whose controls alone join the Tab
        // order; Enter clicks and opens the row, a double click opens it, Delete raises a removal the application wired.
        _ = root.Attribute("role", "list");
        _ = root.Attribute("tabindex", "0");
        RenderAccessibleName(context, root);
        RenderRowsRemove(context, root);

        RenderFlagClass(context, root, KeyValueActionComponent.ShowRowSeparatorsProperty, "ui-key-value-action--no-separators", WebValueCondition.IsFalse);
        RenderFlagClass(context, root, KeyValueActionComponent.StretchValueProperty, "ui-key-value-action--no-stretch", WebValueCondition.IsFalse);
        RenderFlagClass(context, root, KeyValueActionComponent.ShowActionsProperty, "ui-key-value-action--no-actions", WebValueCondition.IsFalse);
        RenderEmptyStateSwitch(context, root);

        SurfaceStyleRenderer.RenderSurface(context, root, ISurfaceStyleComponent.SurfaceProperty);

        BorderStyleRenderer.RenderBorderStyle(context, root);

        RenderFlagClass(context, root, IRowHoverableComponent.RowHoverableProperty, "ui-key-value-action--row-hover");

        _ = ResolveRenderValue(context, KeyValueActionComponent.EditableProperty, out bool? editable, out _);

        if (editable == true)
            _ = root.Class(EditableClassName);

        var more = DrawsRowContextMenuButton(context);

        if (more)
            _ = root.Class(WebClassNames.KeyValueActionRowMore);

        RenderTemplates(context, root);
        RegisterItemsTemplateMetadata(context, composite: editable == true ? EditableCompositeItem : CompositeItem, rowDecorator: more ? RowMoreDecorator : null);
        RegisterItemsFilterSortMetadata(context);

        RenderRows(context, root, editable == true, more);
    }

    /// <summary>Renders the rows into an inner host; the client's lookup searches descendants only, so the root cannot be it.</summary>
    private static void RenderRows(WebRenderContext context, IHtmlElementBuilder root, bool editable, bool more)
    {
        (IReadOnlyList<object?> items, var isBound) = ResolveItems(context);

        RenderItemsHost(context, root, "ui-key-value-action__host", items, isBound, RowClassName, renderItems: host =>
        {
            RegisterServerRenderedItemValues(context, items);

            for (var i = 0; i < items.Count; i++)
                RenderRow(context, host, items[i], editable, more);
        });
    }

    private static void RenderRow(WebRenderContext context, IHtmlElementBuilder host, object? item, bool editable, bool more)
    {
        _ = host.Element("div", row =>
        {
            _ = row.Class(RowClassName);
            _ = row.Attribute("role", RowRole);

            StampTemplateSlotAsHost(context, row, item, TemplateNames.Row);
            RenderStampedRowAbilities(context, row, item);

            // The row template is stamped, not rendered, so the flag it carries is written here under the slot's own context.
            if (editable && ForStampedSlot(context, row, item, TemplateNames.Row) is WebRenderContext rowContext)
                DefaultRowTemplateRenderer.RenderEditing(rowContext, row);

            RenderNamedTemplateSlot(context, row, item, TemplateNames.Key, KeyClassName);
            RenderNamedTemplateSlot(context, row, item, TemplateNames.Value, ValueClassName);

            if (editable)
                RenderNamedTemplateSlot(context, row, item, TemplateNames.ValueInput, ValueInputClassName, nameof(IKeyValueActionModel.InputTemplate));

            RenderNamedTemplateSlot(context, row, item, TemplateNames.Action, ActionClassName);

            if (editable)
                RenderNamedTemplateSlot(context, row, item, TemplateNames.EditAction, EditActionClassName);

            if (more)
                RenderRowContextMenuButton(context, row);
        });
    }
}
