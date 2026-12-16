using System;
using System.Collections.Generic;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Items;
using NE.Standard.UI.Primitives.Styling;

namespace NE.Test.Standard.UI.Hosting;

[UIAuthorize]
internal sealed class UITestRuntimeView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.runtime";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TextComponent().BindTitle(nameof(UITestController.Title)))
            .AddChild(new TextInputComponent().BindValue(nameof(UITestController.Title)))
            .AddChild(new TextComponent().BindContext(nameof(UITestController.CurrentItem)).BindTitle(nameof(UITestItem.Title), UIBindingScope.Relative))
            .AddChild(new ButtonComponent().OnClick(nameof(UITestController.Click)))
            .AddChild(new ButtonComponent().OnClick(nameof(UITestController.SetTitleFromCommand)))
            .AddChild(new ButtonComponent().OnClick(nameof(UITestController.ThrowingCommand)))
            .AddChild(new ButtonComponent().OnClick(nameof(UITestController.ShowDialog)))
            .AddChild(new ButtonComponent().OnClick(nameof(UITestController.CancelledCommand)))
            .AddChild(new ButtonComponent().OnClick(nameof(UITestController.BackgroundWork)))
            .AddChild(new ButtonComponent().OnClick(nameof(UITestController.SecondBackgroundWork)))
            .AddChild(new ButtonComponent().OnClick(nameof(UITestController.SetPriority), UIAction.ArgRoot("priority", nameof(UITestController.PriorityOrdinal))))
            .AddChild(new ButtonComponent().OnClick(nameof(UITestController.SetTitleFromEventKeys), UIAction.ArgEventKey("first", 0), UIAction.ArgEventKey("second", 1)))
            .AddChild(new ItemsViewComponent()
                .BindItems(nameof(UITestController.Items))
                .SetTemplate(
                    new DefaultButtonTemplate()
                        .OnClick(nameof(UITestController.SetTitleFromCurrentItem), UIAction.ArgCurrentItem("item"))
                        .BindTitle(nameof(UITestItem.Title), UIBindingScope.Relative)
                )
            );

    protected override IReadOnlyList<UIDialog> CreateDialogs()
        => [new UIDialog { Key = "test-dialog", Content = new ContainerComponent() }];
}

internal sealed class UITestStaticView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.static";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TextComponent().SetTitle("Static"));
}

internal sealed class UITestKeyValueActionRowClickView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.key-value-action-row-click";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new KeyValueActionComponent()
                .BindItems(nameof(UITestController.Items))
                .OnItemClickWithItem(nameof(UITestController.SetTitleFromCurrentItem))
            );
}

internal sealed class UILocalLifecycleEventView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.local-lifecycle-event";

    public string EventName { get; set; } = EventNames.BeforeClick;

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ButtonComponent().On(EventName, nameof(UITestController.Click)));
}

/// <summary>Authorized for a role no test session carries, so reaching it is always a forbidden refusal.</summary>
[UIAuthorize("admin")]
internal sealed class UITestAdminOnlyView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.admin-only";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent().AddChild(new TextComponent().SetTitle("Admin only"));
}

internal sealed class UITestLoginView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.login";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TextComponent().SetTitle("Login"));
}

[UIViewRuntime(CompilationMode = UIViewCompilationMode.Lazy)]
internal sealed class UITestThrowingView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.throwing-view";

    protected override IVisualComponent CreateContent()
        => throw new InvalidOperationException("Boom from throwing view.");
}

internal sealed class UITestErrorMessageView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.error-message";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TextComponent().SetTitle("Error"));
}

internal sealed class UIHostRuntimeScenarioView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "host-runtime-scenario";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TextComponent().BindTitle(nameof(UIHostRuntimeScenarioController.Title)))
            .AddChild(new TextInputComponent().BindValue(nameof(UIHostRuntimeScenarioController.Title)))
            .AddChild(new TextComponent().BindTitle(nameof(UIHostRuntimeScenarioController.LastUploadFileName)))
            .AddChild(new ButtonComponent().OnClick(nameof(UIHostRuntimeScenarioController.SetTitleFromCommand)))
            .AddChild(new ButtonComponent().OnClick(nameof(UIHostRuntimeScenarioController.BumpTitle)))
            .AddChild(new ButtonComponent().OnClick(nameof(UIHostRuntimeScenarioController.BackgroundWork)))
            .AddChild(new ButtonComponent().OnClick(nameof(UIHostRuntimeScenarioController.BackgroundFailure)))
            .AddChild(new ButtonComponent().OnClick(nameof(UIHostRuntimeScenarioController.ThrowingCommand)))
            .AddChild(new ButtonComponent().OnClick(nameof(UIHostRuntimeScenarioController.ShowDetailsDialog)))
            .AddChild(new ButtonComponent().OnClick(nameof(UIHostRuntimeScenarioController.DownloadReport)))
            .AddChild(new ButtonComponent().OnClick(nameof(UIHostRuntimeScenarioController.ReadUploadSelection)))
            .AddChild(new ButtonComponent().OnClick(nameof(UIHostRuntimeScenarioController.NavigateToError)))
            .AddChild(new ButtonComponent().OnClick(nameof(UIHostRuntimeScenarioController.ReportFromStaticCommand)))
            .AddChild(new ButtonComponent().OnClick(nameof(UIHostRuntimeScenarioController.AddThreeItems)))
            .AddChild(new ButtonComponent().OnClick(
                nameof(UIHostRuntimeScenarioController.SetTitleFromEventKeys),
                UIAction.ArgEventKey("first", 0),
                UIAction.ArgEventKey("second", 1)
                )
            )
            .AddChild(new ItemsViewComponent()
                .BindItems(nameof(UIHostRuntimeScenarioController.Items))
                .SetTemplate(
                    new DefaultButtonTemplate()
                        .OnClick(
                            nameof(UIHostRuntimeScenarioController.SetTitleFromCurrentItem),
                            UIAction.ArgCurrentItem("item")
                        )
                        .BindTitle(nameof(UITestItem.Title), UIBindingScope.Relative)
                )
            );

    protected override IReadOnlyList<UIDialog> CreateDialogs()
        => [new UIDialog { Key = "details", Content = new ContainerComponent() }];
}

/// <summary>A bound list whose row command takes only the row's key, resolved (and refused) against the collection.</summary>
internal sealed class UITestItemsByKeyView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.items-by-key";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ItemsViewComponent()
                .BindItems(nameof(UIHostRuntimeScenarioController.Items))
                .SetTemplate(
                    new DefaultButtonTemplate()
                        .OnClick(
                            nameof(UIHostRuntimeScenarioController.SelectItemByKey),
                            UIAction.ArgCurrentItemKey("key")
                        )
                        .BindTitle(nameof(UITestItem.Title), UIBindingScope.Relative)
                )
            );
}

/// <summary>A host over a collection property a test can assign a whole new instance to.</summary>
internal sealed class UITestSwappableItemsView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.swappable-items";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ItemsViewComponent("swappable-items")
                .BindItems(nameof(UIHostRuntimeScenarioController.SwappableItems))
                .SetTemplate(
                    new DefaultButtonTemplate()
                        .BindTitle(nameof(UITestItem.Title), UIBindingScope.Relative)
                )
            );
}

/// <summary>A formatted input beside a plain one: a rejected value stops at the controller, the rest still applies.</summary>
internal sealed class UITestFormattedInputView : UIViewBase, IUIViewDefinition
{
    public const string RejectionMessage = "Enter a date as DD.MM.YYYY.";

    public static string ViewKey => "test.formatted-input";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new DateInputComponent("ship-date")
                .SetFormat("dd.MM.yyyy")
                .SetCulture("ru-RU")
                .SetFormatMessage(RejectionMessage)
                .BindValue(nameof(UIHostRuntimeScenarioController.ShipDate))
            )
            .AddChild(new DateInputComponent("delivery-date")
                .SetFormat("dd.MM.yyyy")
                .SetCulture("ru-RU")
                .BindValue(nameof(UIHostRuntimeScenarioController.ShipDate))
            )
            .AddChild(new DateInputComponent("pickup-date")
                .SetFormat("dd.MM.yyyy")
                .SetCulture("ru-RU")
                .SetFormatMessage(RejectionMessage)
                .AsContent(IFormattedInputComponent.FormatMessageProperty)
                .BindValue(nameof(UIHostRuntimeScenarioController.ShipDate))
            )
            .AddChild(new TextInputComponent("title-input").BindValue(nameof(UIHostRuntimeScenarioController.Title)));
}

/// <summary>An input whose value is buffered client-side until its <c>FormId</c> submits it.</summary>
internal sealed class UITestOnSubmitFormView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.on-submit-form";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TextInputComponent("note-input")
                .SetFormId("note-form")
                .BindValue(nameof(UIHostRuntimeScenarioController.Title), UIBindingScope.Root, UIBindingMode.OnSubmit)
            )
            .AddChild(new ButtonComponent("note-save").OnSubmit("note-form", nameof(UIHostRuntimeScenarioController.BumpTitle)));
}

internal sealed class UITestTemplateKeyItemsView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.template-key-items";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ItemsViewComponent()
                .BindItems(nameof(UIHostRuntimeScenarioController.Items))
                .SetTemplateKeyProperty(nameof(UITestItem.Title))
                .SetFallbackTemplateKey("a")
                .AddTemplateVariant("a", new TextComponent().SetTitle("A"))
                .AddTemplateVariant("b", new TextComponent().SetTitle("B"))
            );
}

/// <summary>Two template variants, each binding its own nested collection — only the worn one is stamped.</summary>
internal sealed class UITestVariantCollectionItemsView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.variant-collection-items";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ItemsViewComponent()
                .BindItems(nameof(UIHostRuntimeScenarioController.VariantItems))
                .SetTemplateKeyProperty(nameof(UITestVariantItem.Title))
                .SetFallbackTemplateKey("a")
                .AddTemplateVariant("a", new ItemsViewComponent()
                    .BindItems(nameof(UITestVariantItem.AItems), UIBindingScope.Relative)
                    .SetTemplate(new DefaultTextTemplate().BindTitle(nameof(UITestItem.Title), UIBindingScope.Relative))
                )
                .AddTemplateVariant("b", new ItemsViewComponent()
                    .BindItems(nameof(UITestVariantItem.BItems), UIBindingScope.Relative)
                    .SetTemplate(new DefaultTextTemplate().BindTitle(nameof(UITestItem.Title), UIBindingScope.Relative))
                )
            );
}

/// <summary>Two row variants, each with a context menu bound to the row's own entries.</summary>
internal sealed class UITestVariantMenuItemsView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.variant-menu-items";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ItemsViewComponent()
                .BindItems(nameof(UIHostRuntimeScenarioController.VariantItems))
                .SetTemplateKeyProperty(nameof(UITestVariantItem.Title))
                .AddTemplateVariant("a", Row("menu-a"))
                .AddTemplateVariant("b", Row("menu-b"))
            );

    private static StackPanelComponent Row(string menuName)
        => new StackPanelComponent()
            .SetContextMenu(new MenuComponent(menuName).BindItems(nameof(UITestVariantItem.Menu), UIBindingScope.Relative))
            .AddChild(new TextComponent().SetTitle("row"));
}

/// <summary>
/// A windowed feed grouped by day, whose rows wear a variant by kind with a context menu each, and an author-declared list grouped the
/// same way; each group header is a clickable surface handing its command the group and the item it is drawn from.
/// </summary>
internal sealed class UITestFeedView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.feed";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ButtonComponent().OnClick(nameof(UIHostRuntimeScenarioController.FlipFeedItem)))
            .AddChild(new ItemsViewComponent("runtime-feed")
                .BindSource(nameof(UIHostRuntimeScenarioController.Feed))
                .SetTemplateKeyProperty(nameof(UITestFeedItem.Kind))
                .AddTemplateVariant("a", Row("feed-menu-a"))
                .AddTemplateVariant("b", Row("feed-menu-b"))
                .SetGroupTemplate(Header("feed-header", nameof(UIHostRuntimeScenarioController.OpenGroup)))
            )
            .AddChild(new ItemsViewComponent("static-feed")
                .SetItems([new UITestFeedItem("s1", "day-1"), new UITestFeedItem("s2", "day-2")])
                .SetTemplate(new TextComponent().BindTitle(nameof(UITestFeedItem.Id), UIBindingScope.Relative))
                .SetGroupTemplate(Header("static-header", nameof(UIHostRuntimeScenarioController.OpenStaticGroup)))
            );

    private static StackPanelComponent Row(string menuName)
        => new StackPanelComponent()
            .SetContextMenu(new MenuComponent(menuName).BindItems(nameof(UITestFeedItem.Menu), UIBindingScope.Relative))
            .AddChild(new TextComponent().BindTitle(nameof(UITestFeedItem.Id), UIBindingScope.Relative));

    private static SurfaceComponent Header(string id, string command)
        => new SurfaceComponent(id)
            .SetClickable(true)
            .OnClick(command, UIAction.ArgGroupKey("group"), UIAction.ArgCurrentItemKey("anchor"))
            .SetContent(new TextComponent().BindTitle(nameof(UITestFeedItem.Group), UIBindingScope.Relative));
}

/// <summary>A tree whose default node and whose folder kind each open a menu bound to the node's own entries.</summary>
internal sealed class UITestCompositeSlotCollectionView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.composite-slot-collection";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TreeComponent("composite-tree")
                .BindItems(nameof(UIHostRuntimeScenarioController.Nodes))
                .ConfigureDefaultNode(node => node.SetContextMenu(new MenuComponent("plain-menu").BindItems(nameof(UITestActionNode.Actions), UIBindingScope.Relative)))
                .AddNodeKind("folder", node => node.SetContextMenu(new MenuComponent("folder-menu").BindItems(nameof(UITestActionNode.Actions), UIBindingScope.Relative)))
            );
}

/// <summary>A table whose one column draws, in every row, a list bound to the row's own collection.</summary>
internal sealed class UITestTableCellCollectionView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.table-cell-collection";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TableComponent("cell-table")
                .BindItems(nameof(UIHostRuntimeScenarioController.VariantItems))
                .AddTextColumn("Title", nameof(UITestVariantItem.Title))
                .AddColumn(
                    "Children",
                    new ItemsViewComponent("cell-list").BindItems(nameof(UITestVariantItem.AItems), UIBindingScope.Relative).SetTemplate(new DefaultTextTemplate().BindTitle(nameof(UITestItem.Title), UIBindingScope.Relative)),
                    key: "children"
                )
            );
}

/// <summary>
/// Rows that move: a list whose rows each hold a list of their own, both draggable, a table beside them, and a list that names its
/// move before its template.
/// </summary>
internal sealed class UITestItemMoveView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.item-move";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ItemsViewComponent("move-list")
                .BindItems(nameof(UIHostRuntimeScenarioController.VariantItems))
                .SetDraggable(true)
                .SetTemplate(new ItemsViewComponent("move-inner")
                    .BindItems(nameof(UITestVariantItem.AItems), UIBindingScope.Relative)
                    .SetDraggable(true)
                    .OnItemMove(
                        nameof(UIHostRuntimeScenarioController.MoveChild),
                        UIAction.ArgEventKey("row", 0),
                        UIAction.ArgCurrentItemKey("id"),
                        UIAction.ArgEventValue("index")
                    )
                )
                .OnItemMoveWithItemKey(nameof(UIHostRuntimeScenarioController.MoveVariantItem))
            )
            .AddChild(new TableComponent("move-table")
                .BindItems(nameof(UIHostRuntimeScenarioController.Items))
                .SetDraggable(true)
                .SetDragKind("card")
                .AddTextColumn("Title", nameof(UITestItem.Title))
                .OnItemMoveWithItemKey(nameof(UIHostRuntimeScenarioController.MoveItem))
            )
            .AddChild(new TextComponent("drop-target").OnDrop("card", nameof(UIHostRuntimeScenarioController.TakeCards)))
            .AddChild(new ItemsViewComponent("move-early")
                .BindItems(nameof(UIHostRuntimeScenarioController.Items))
                .SetDraggable(true)
                .OnItemMoveWithItemKey(nameof(UIHostRuntimeScenarioController.MoveItemNamedFirst))
                .SetTemplate(new DefaultTextTemplate().BindTitle(nameof(UITestItem.Title), UIBindingScope.Relative))
            );
}

internal sealed class UITestInteractionView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.interaction";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TextInputComponent("source-input"))
            // A command to run, or the page would raise no before-click for the target to react to.
            .AddChild(new ButtonComponent("source-button").OnClick("Save"))
            .AddChild(new TextComponent("property-target")
                .Interact("source-input", IInputComponent.ValueProperty, IVisualComponent.VisibilityProperty, UIComparisonOperator.Required, null, UIVisibility.Visible, UIVisibility.Collapsed)
            )
            .AddChild(new TextComponent("event-target")
                .InteractBeforeClick("source-button", IVisualComponent.VisibilityProperty, UIVisibility.Collapsed)
            );
}

/// <summary>An effect outside the framework's own set, raised straight from an interaction: the kind vocabulary is open.</summary>
internal sealed class AddOnGestureEffect : ClientEffect
{
    public override string Kind => "acme.confetti";

    public override bool CanRunInInteraction => true;
}

internal sealed class AddOnRoundTripEffect : ClientEffect
{
    public override string Kind => "acme.publish";
}

internal sealed class UITestAddOnEffectView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.add-on-effect";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ButtonComponent("source-button"))
            .AddChild(new TextComponent("effect-target")
                .InteractOn("source-button", "click", new AddOnGestureEffect())
            );
}

internal sealed class UITestRefusedEffectView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.refused-effect";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ButtonComponent("source-button"))
            .AddChild(new TextComponent("effect-target")
                .InteractOn("source-button", "click", new AddOnRoundTripEffect())
            );
}

internal sealed class UITestItemsViewRulesView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.items-view-rules";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TextInputComponent("search-input"))
            .AddChild(new ButtonComponent("sort-toggle"))
            .AddChild(new ItemsViewComponent("items")
                .AddItem(new UITestItem("item-1", "First"))
                .FilterBy(
                    "search-input",
                    IInputComponent.ValueProperty,
                    nameof(UITestItem.Title)
                )
                .SortBy(
                    "sort-toggle",
                    IVisualComponent.VisibilityProperty,
                    nameof(UITestItem.Title),
                    UIItemsSortDirection.Ascending,
                    UIComparisonOperator.Equal,
                    true
                )
                .ConfigureDefaultTemplate(template =>
                    _ = template.BindTitle(nameof(UITestItem.Title), UIBindingScope.Relative)
                )
            );
}

internal sealed class UITestResolvableItemsViewRuntimeView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.resolvable-items-view-runtime";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TextInputComponent("runtime-search-input").BindValue(nameof(UIHostRuntimeScenarioController.RuntimeResolvableValue)))
            .AddChild(new ButtonComponent("runtime-sort-toggle"))
            .AddChild(new ItemsViewComponent("runtime-items")
                .BindItems(nameof(UIHostRuntimeScenarioController.Items))
                .BindItemsView(nameof(UIHostRuntimeScenarioController.RuntimeItemsView))
                .ConfigureDefaultTemplate(template =>
                    _ = template.BindTitle(nameof(UITestItem.Title), UIBindingScope.Relative)
                )
            )
            .AddChild(new ButtonComponent().OnClick(nameof(UIHostRuntimeScenarioController.ReturnResolvableEffects)))
            .AddChild(new ButtonComponent().OnClick(nameof(UIHostRuntimeScenarioController.ReturnUnresolvableEffect)));
}

internal sealed class UITestItemSourceRuntimeView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.item-source-runtime";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TextInputComponent("runtime-window-filter")
                .BindValue(nameof(UIHostRuntimeScenarioController.MessageFilter))
            )
            .AddChild(new TextInputComponent("runtime-window-title").BindValue(nameof(UIHostRuntimeScenarioController.Title)))
            .AddChild(new ItemsViewComponent("runtime-windowed-items")
                .BindSource(nameof(UIHostRuntimeScenarioController.Messages))
                .FilterBy("runtime-window-filter", IInputComponent.ValueProperty, nameof(UITestMessageItem.Title))
                .SetTemplate(new ContainerComponent()
                    .AddChild(new TextInputComponent("runtime-window-item-input")
                        .BindValue(nameof(UITestMessageItem.Title), UIBindingScope.Relative, UIBindingMode.TwoWay)
                        .OnEnter(nameof(UIHostRuntimeScenarioController.EnterOnMessage), UIAction.ArgCurrentItemKey("key"))
                        .OnEscape(nameof(UIHostRuntimeScenarioController.CancelOnMessage), UIAction.ArgCurrentItemKey("key"))
                    )
                    .AddChild(new DateInputComponent("runtime-window-item-due")
                        .SetFormat("dd.MM.yyyy")
                        .SetCulture("ru-RU")
                        .BindValue(nameof(UITestMessageItem.Due), UIBindingScope.Relative, UIBindingMode.TwoWay)
                    )
                )
            );
}

internal sealed class UITestInitialOneWayToSourceView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.initial-one-way-to-source";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TextInputComponent().Bind(IInputComponent.ValueProperty, nameof(UIHostRuntimeScenarioController.Title), mode: UIBindingMode.OneWayToSource));
}

/// <summary>Two null-valued bindings: one onto a property the view also set by hand, one onto a registered default.</summary>
internal sealed class UITestBoundDefaultView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.bound-default";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TextComponent()
                .SetTitle("Authored")
                .BindTitle(nameof(UIHostRuntimeScenarioController.UnsetTitle))
            )
            .AddChild(new TextComponent()
                .BindTextAlignment(nameof(UIHostRuntimeScenarioController.UnsetTextAlignment))
            );
}

/// <summary>A tabs view over a bound collection, whose caption and order are the two values a tab writes back.</summary>
internal sealed class UITestTabsViewView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.tabs-view";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TabsViewComponent("tabs-view")
                .BindItems(nameof(UIHostRuntimeScenarioController.Tabs))
                .SetDraggable(true)
                .SetTabMenuEntries(UITabMenuEntries.Pin)
                .SetPageTemplate(new TextComponent().BindTitle(nameof(TabItem.Title), UIBindingScope.Relative))
            );
}

/// <summary>A bound collection whose item template holds a two-way input, so a write is addressed by the item's own key.</summary>
internal sealed class UITestItemValueView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.item-value";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ItemsViewComponent("item-value-items")
                .BindItems(nameof(UIHostRuntimeScenarioController.Items))
                .SetTemplate(new TextInputComponent("item-title-input")
                    .BindValue(nameof(UITestItem.Title), UIBindingScope.Relative)
                )
            );
}

/// <summary>A row template's two-way input bound in the default (Root) scope: one controller value every row writes.</summary>
internal sealed class UITestRowSharedValueView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.row-shared-value";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ItemsViewComponent("row-shared-items")
                .BindItems(nameof(UIHostRuntimeScenarioController.Items))
                .SetTemplate(new TextInputComponent("row-shared-input").BindValue(nameof(UIHostRuntimeScenarioController.Title)))
            );
}

/// <summary>A static items view nested inside a bound one, so the click site sits in two item scopes.</summary>
/// <summary>Three items views deep: bound rows, each with static entries, each of those with static entries of its own.</summary>
internal sealed class UITestDeepItemsView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.deep-items";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ItemsViewComponent("deep-outer")
                .BindItems(nameof(UIHostRuntimeScenarioController.Items))
                .SetTemplate(new ContainerComponent()
                    .AddChild(new ItemsViewComponent("deep-middle")
                        .SetItems([new TextItem { Id = "m-1", Title = "One" }, new TextItem { Id = "m-2", Title = "Two" }])
                        .SetTemplate(new ContainerComponent()
                            .AddChild(new ItemsViewComponent("deep-inner")
                                .SetItems([new TextItem { Id = "e-1", Title = "Alpha" }, new TextItem { Id = "e-2", Title = "Beta" }])
                                .SetTemplate(new ButtonComponent("deep-entry")
                                    .OnClick(nameof(UIHostRuntimeScenarioController.SetTitleFromDeepEntry), UIAction.ArgEventKey("row", 0), UIAction.ArgParent("middle", nameof(TextItem.Title)), UIAction.ArgCurrentItemKey("entry"))
                                )
                            )
                        )
                    )
                )
            );
}

internal sealed class UITestNestedStaticItemsView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.nested-static-items";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ItemsViewComponent("outer-items")
                .BindItems(nameof(UIHostRuntimeScenarioController.Items))
                .SetTemplate(new ContainerComponent()
                    .AddChild(new ItemsViewComponent("inner-items")
                        .SetItems(
                        [
                            new TextItem { Id = "entry-1", Title = "One" },
                            new TextItem { Id = "entry-2", Title = "Two" }
                        ])
                        .SetTemplate(new ButtonComponent("inner-entry")
                            .OnClick(
                                nameof(UIHostRuntimeScenarioController.SetTitleFromNestedEntry),
                                UIAction.ArgParent("row", nameof(UITestItem.Title)),
                                UIAction.ArgCurrentItemKey("entry")
                            )
                        )
                    )
                )
            );
}
