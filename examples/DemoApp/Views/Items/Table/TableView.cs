using System.Collections.Generic;
using DemoApp.Controllers.Base;
using DemoApp.Controllers.Items.Table;
using DemoApp.Views.Base;

namespace DemoApp.Views.Items.Table;

/// <summary>
/// One table over a bound collection and every property that can be bound to it; then what a table is used for: columns of every
/// kind that the viewer arranges and the screen's width thins, chosen rows that open, rows put in order by a grip, and a list in a cell.
/// </summary>
/// <remarks>
/// The table is capped at a height it does not fill, so <c>VerticalScroll</c> has something to do. Most examples share one column set
/// on purpose, so what differs between them is the behaviour and never the table. A filter is the items view's, a table in a card the
/// card's, and a hundred thousand rows the large lists'.
/// </remarks>
internal sealed class TableView : DemoComponentView, IUIViewDefinition
{
    private const string MainGroup = nameof(DemoStandardController.MainGroup);
    private const string AppearanceGroup = nameof(TableController.AppearanceGroup);
    private const string ColumnsGroup = nameof(TableController.ColumnsGroup);
    private const string SelectionGroup = nameof(TableController.SelectionGroup);
    private const string ReorderGroup = nameof(TableController.ReorderGroup);
    private const string ItemsGroup = nameof(TableController.ItemsGroup);
    private const string BorderGroup = nameof(TableController.BorderGroup);
    private const string ActionGroup = nameof(TableController.ActionGroup);
    private const string ChosenGroup = nameof(TableController.ChosenGroup);
    private const string PressedGroup = nameof(TableController.PressedGroup);
    private const string GripGroup = nameof(TableController.GripGroup);

    public static string ViewKey => "demo.items.table";

    protected override string ComponentRoute => "/items/table";
    protected override string Header => "demo.items.table.header";
    protected override string HeaderDescription => "demo.items.table.description";
    protected override (string Route, string Title)? ComposedIn => ("/mechanisms/lists", "demo.nav.mechanisms.lists");

    // The table is named, so the widths a viewer drags are kept in the browser between visits.
    protected override ContainerComponent CreatePreview()
        => DemoUI.CreatePreview(frame => frame.AddChild(new TableComponent("deployments")
            .BindItems<TableController>(static x => x.ItemsGroup.Items)
            .AddTextColumn("Service", nameof(DemoDeploymentRow.Service), UIGridUnit.Auto(min: 112), key: "service")
            .AddTextColumn("Region", nameof(DemoDeploymentRow.Region), UIGridUnit.Auto(min: 96), key: "region")
            .AddTextColumn("Replicas", nameof(DemoDeploymentRow.Replicas), UIGridUnit.Absolute(104), UITextAlignment.End, key: "replicas")
            .AddTextColumn("Status", nameof(DemoDeploymentRow.Status), UIGridUnit.Absolute(120), key: "status")
            .BindStandard()
            .BindSurface<TableController>(static x => x.AppearanceGroup.Surface)
            .BindShowHeader<TableController>(static x => x.AppearanceGroup.ShowHeader)
            .BindStriped<TableController>(static x => x.AppearanceGroup.Striped)
            .BindShowColumnSeparators<TableController>(static x => x.AppearanceGroup.ShowColumnSeparators)
            .BindShowRowSeparators<TableController>(static x => x.AppearanceGroup.ShowRowSeparators)
            .BindRowHoverable<TableController>(static x => x.AppearanceGroup.RowHoverable)
            .BindResizableColumns<TableController>(static x => x.ColumnsGroup.ResizableColumns)
            .BindReorderableColumns<TableController>(static x => x.ColumnsGroup.ReorderableColumns)
            .BindHorizontalScroll<TableController>(static x => x.ColumnsGroup.HorizontalScroll)
            .BindVerticalScroll<TableController>(static x => x.ColumnsGroup.VerticalScroll)
            .BindScrollFade<TableController>(static x => x.ColumnsGroup.ScrollFade)
            .BindSelection(SelectionGroup)
            .BindReorder(ReorderGroup)
            .OnItemMoveWithItemKey(nameof(TableController.MoveRow))
            .BindBorder(BorderGroup)
            .SetMaxHeight(UILayoutLength.Absolute(228))
            .SetPlacement(1, 1, 24, 1)
        ), contentMinHeight: 280, framed: false);

    protected override ContainerComponent CreateOptions()
        => DemoUI.CreateOptions(
            DemoUI.CreateOptionSection(MainGroup, "Standard"),
            DemoUI.CreateOptionSection(AppearanceGroup, "Appearance"),
            DemoUI.CreateOptionSection(ColumnsGroup, "Columns & Scroll"),
            DemoUI.CreateOptionSection(SelectionGroup, "Selection"),
            DemoUI.CreateOptionSection(ReorderGroup, "Reorder"),
            DemoUI.CreateOptionSection(ItemsGroup, "Rows"),
            DemoUI.CreateOptionSection(BorderGroup, "Border")
        );

    protected override IVisualComponent[] CreateExamples()
        // The multi-column typed fleet table across full width, followed by two balanced pairs of focused behaviour tables.
        => [CreateColumnKindsGroup(), .. DemoUI.CreateColumns([CreateChosenGroup(), CreateGripGroup()], [CreatePressedGroup(), CreateCellListGroup()])];

    protected override IReadOnlyList<DemoComponentTab> CreateExtraTabs()
        => [new DemoComponentTab("styles", "demo.tab.styles", [CreateBulkFilterSortGroup(), CreateCrossTableDropGroup()])];

    /// <summary>
    /// Typed columns across full width: icons, row header, version, region, right-aligned metrics, status badge, link and row action.
    /// </summary>
    private static ContainerComponent CreateColumnKindsGroup()
    {
        return DemoUI.CreateExample("Typed columns (text, badge, link, actions)",
            new TableComponent("fleet-columns")
                .SetHorizontalScroll(UIScrollMode.Auto)
                .SetItems(DemoDeploymentRow.CreateDeployments())
                .ConfigureDefaultRow(row => row
                    .BindTooltipTitle<DemoDeploymentRow>(static x => x.Service, UIBindingScope.Relative)
                    .BindTooltipImage<DemoDeploymentRow>(static x => x.PreviewImage, UIBindingScope.Relative)
                    .BindTooltip<DemoDeploymentRow>(static x => x.Summary, UIBindingScope.Relative)
                )
                .AddColumn("", new TextComponent()
                    .BindIcon<DemoDeploymentRow>(static x => x.Icon, UIBindingScope.Relative)
                    .SetIconColor(UIThemeColor.Default),
                    UIGridUnit.Absolute(44), UITextAlignment.Center
                )
                .AddTextColumn("Service", nameof(DemoDeploymentRow.Service), UIGridUnit.Star(1.6), key: "service", icon: DemoIcons.Outline(DemoIcons.Server))
                .SetRowHeaderColumn("service")
                .AddTextColumn("Version", nameof(DemoDeploymentRow.Version), UIGridUnit.Star(0.9), key: "version")
                .AddTextColumn("Region", nameof(DemoDeploymentRow.Region), UIGridUnit.Star(1.0), key: "region", icon: DemoIcons.Outline(DemoIcons.Region))
                .AddTextColumn("Replicas", nameof(DemoDeploymentRow.Replicas), UIGridUnit.Absolute(104), UITextAlignment.End, key: "replicas", icon: DemoIcons.Outline(DemoIcons.Replicas))
                .AddTextColumn("p95", nameof(DemoDeploymentRow.Latency), UIGridUnit.Absolute(92), UITextAlignment.End, key: "latency")
                .AddColumn("Status", new TextComponent()
                    .BindBadgeTitle<DemoDeploymentRow>(static x => x.Status, UIBindingScope.Relative)
                    .BindBadgeVariant<DemoDeploymentRow>(static x => x.StatusVariant, UIBindingScope.Relative),
                    UIGridUnit.Absolute(120), key: "status"
                )
                .AddTextColumn("Updated", nameof(DemoDeploymentRow.Updated), UIGridUnit.Absolute(96), UITextAlignment.End, key: "updated")
                .AddColumn("Runbook", new LinkComponent()
                    .SetTitle("Notes")
                    .SetUrl("/screens/notes")
                    .SetVerticalAlignment(UIAlignment.Center),
                    UIGridUnit.Absolute(80), key: "runbook"
                )
                // The button's click is its own, never the row's: a control inside a row keeps its press.
                .AddColumn("", new ButtonComponent()
                    .SetVariant(UIButtonVariant.Ghost)
                    .SetSize(UISize.Small)
                    .SetIcon(DemoIcons.Outline(DemoIcons.Refresh))
                    .SetTooltip("Restart")
                    .OnClick(nameof(TableController.RestartRow), UIAction.ArgCurrentItemKey("id")),
                    UIGridUnit.Absolute(48), UITextAlignment.End
                )
                .SetColumnIcon("status", DemoIcons.Outline(DemoIcons.Alert), UIThemeColor.Warning)
                .HideColumnBelow("updated", UIResponsiveTier.Xl)
                .HideColumnBelow("latency", UIResponsiveTier.Xl)
                .HideColumnBelow("region", UIResponsiveTier.Md)
                .HideColumnBelow("replicas", UIResponsiveTier.Sm)
                .SetReorderableColumns(true)
                .SetShowColumnSeparators(true),
            columns: 24,
            note: "Drag headers to reorder columns (`SetReorderableColumns`, persisted per browser); narrow the viewport to watch secondary columns step down via `HideColumnBelow`.",
            context: ActionGroup
        );
    }

    /// <summary>
    /// Multi-row checkbox selection paired with striped rows, row hover wash, and double-click / Enter open.
    /// </summary>
    private static ContainerComponent CreateChosenGroup()
    {
        return DemoUI.CreateExample("Row selection",
            new TableComponent()
                .SetHorizontalScroll(UIScrollMode.Auto)
                .SetItems(DemoDeploymentRow.CreateDeployments().GetRange(0, 6))
                .AddTextColumn("Service", nameof(DemoDeploymentRow.Service), UIGridUnit.Star(1.4))
                .AddTextColumn("Region", nameof(DemoDeploymentRow.Region), UIGridUnit.Star(1.0))
                .AddTextColumn("Replicas", nameof(DemoDeploymentRow.Replicas), UIGridUnit.Absolute(88), UITextAlignment.End)
                .AddTextColumn("Status", nameof(DemoDeploymentRow.Status), UIGridUnit.Absolute(104))
                .SetSelectionMode(UISelectionMode.Many)
                .SetSelectedKeys(["panel", "status-page"])
                .SetRowHoverable(true)
                .SetStriped(true)
                .OnItemOpenWithItemKey(nameof(TableController.OpenChosenRow)),
            note: "Header checkbox toggles all rows and Shift-click selects ranges; double-click or Enter opens a row without altering selection.",
            context: ChosenGroup
        );
    }

    /// <summary>
    /// Clickable rows without selection, resizable headers, and full ARIA grid keyboard navigation.
    /// </summary>
    private static ContainerComponent CreatePressedGroup()
    {
        return DemoUI.CreateExample("Row click & keyboard grid navigation",
            new TableComponent()
                .SetHorizontalScroll(UIScrollMode.Auto)
                .SetItems(DemoDeploymentRow.CreateDeployments().GetRange(0, 6))
                .AddTextColumn("Service", nameof(DemoDeploymentRow.Service), UIGridUnit.Star(1.4))
                .AddTextColumn("Region", nameof(DemoDeploymentRow.Region), UIGridUnit.Star(1.0))
                .AddTextColumn("Version", nameof(DemoDeploymentRow.Version), UIGridUnit.Absolute(92))
                .AddTextColumn("Replicas", nameof(DemoDeploymentRow.Replicas), UIGridUnit.Absolute(88), UITextAlignment.End)
                .SetRowHoverable(true)
                .SetResizableColumns(true)
                .OnItemClickWithItemKey(nameof(TableController.OpenPressedRow)),
            note: "Arrow keys navigate cells, Enter/Space activates a row, and Shift+Left/Right on a focused header resizes its column.",
            context: PressedGroup
        );
    }

    /// <summary>
    /// Leading drag handle pinned alongside the first column; fits half-width desktop without clipping while pinning cleanly on phones.
    /// </summary>
    private static ContainerComponent CreateGripGroup()
    {
        return DemoUI.CreateExample("Row reordering via drag handle",
            new TableComponent()
                .SetHorizontalScroll(UIScrollMode.Auto)
                .BindItems<TableRolloutGroupContext>(static x => x.Rows, UIBindingScope.Relative)
                .AddTextColumn("Service", nameof(DemoDeploymentRow.Service), UIGridUnit.Absolute(120), pinned: true)
                .AddTextColumn("Region", nameof(DemoDeploymentRow.Region), UIGridUnit.Star(1.0))
                .AddTextColumn("Replicas", nameof(DemoDeploymentRow.Replicas), UIGridUnit.Absolute(88), UITextAlignment.End)
                .AddTextColumn("Status", nameof(DemoDeploymentRow.Status), UIGridUnit.Absolute(104))
                .SetSelectionMode(UISelectionMode.One)
                .SetDraggable(true)
                .SetDragHandle(UIDragHandlePlacement.Start)
                .OnItemMoveWithItemKey(nameof(TableController.MoveGripRow)),
            note: "Leading drag grip (`UIDragHandlePlacement.Start`) stays pinned with `Service`; use Alt+Up/Down to reorder the selected row via keyboard.",
            context: GripGroup
        );
    }

    /// <summary>
    /// A cell hosting a nested wrapping <c>ItemsViewComponent</c> bound to the row's own server list, with text selection enabled.
    /// </summary>
    private static ContainerComponent CreateCellListGroup()
    {
        return DemoUI.CreateExample("Nested list inside a cell",
            new TableComponent()
                .SetHorizontalScroll(UIScrollMode.Auto)
                .SetItems(
                [
                    new DemoServiceServers { Id = "billing", Service = "Billing", Servers = { new TextItem { Id = "api-eu-west-1", Title = "api-eu-west-1" }, new TextItem { Id = "api-eu-west-2", Title = "api-eu-west-2" }, new TextItem { Id = "db-eu-west-1", Title = "db-eu-west-1" } } },
                    new DemoServiceServers { Id = "panel", Service = "Panel", Servers = { new TextItem { Id = "panel-eu-west-1", Title = "panel-eu-west-1" }, new TextItem { Id = "panel-eu-west-2", Title = "panel-eu-west-2" } } },
                    new DemoServiceServers { Id = "dns", Service = "DNS", Servers = { new TextItem { Id = "web-eu-west-1", Title = "web-eu-west-1" } } },
                    new DemoServiceServers { Id = "metrics", Service = "Metrics", Servers = { new TextItem { Id = "api-us-east-1", Title = "api-us-east-1" }, new TextItem { Id = "db-us-east-2", Title = "db-us-east-2" } } },
                    new DemoServiceServers { Id = "scheduler", Service = "Scheduler", Servers = { new TextItem { Id = "sched-ap-south-1", Title = "sched-ap-south-1" } } }
                ])
                .AddTextColumn("Service", nameof(DemoServiceServers.Service), UIGridUnit.Absolute(112))
                .AddColumn("Servers", new ItemsViewComponent()
                    .BindItems<DemoServiceServers>(static x => x.Servers, UIBindingScope.Relative)
                    .SetOrientation(UIOrientation.Horizontal)
                    .SetLayoutType(UIItemsLayoutType.Wrap)
                    .SetSpacing(4)
                    .SetVerticalAlignment(UIAlignment.Center)
                    .SetTemplate(new TextComponent()
                        .BindBadgeTitle<TextItem>(static x => x.Title, UIBindingScope.Relative)
                        .SetBadgeVariant(UIBadgeVariant.Surface)
                    )
                )
                .SetTextSelectable(true),
            note: "Each cell binds a nested `ItemsViewComponent` to the row's own collection; `SetTextSelectable(true)` enables copy selection."
        );
    }

    private static ContainerComponent CreateBulkFilterSortGroup()
    {
        const string FilterId = "demo-table-bulk-filter";
        const string SortId = "demo-table-bulk-sort";

        return DemoUI.CreateExample("Client FilterBy + SortBy & live BindSelectedKeys bulk actions",
            UILayout.Stack(12,
                UILayout.Ends(
                    UILayout.Row(12,
                        new TextInputComponent(FilterId)
                            .SetAppearance(UIInputAppearance.Filled)
                            .SetTitle("Filter services")
                            .SetPlaceholder("Type DNS or Billing")
                            .SetWidth(UILayoutLength.Absolute(220)),
                        new SelectComponent(SortId)
                            .SetAppearance(UIInputAppearance.Filled)
                            .SetTitle("Sort by")
                            .SetWidth(UILayoutLength.Absolute(180))
                            .SetValue("service-asc")
                            .SetOptions(
                            [
                                new OptionItem { Id = "service-asc", Title = "Service (A → Z)" },
                                new OptionItem { Id = "service-desc", Title = "Service (Z → A)" },
                                new OptionItem { Id = "region-asc", Title = "Region" }
                            ])
                    ),
                    UIButtons.Primary("Mark selected healthy").OnClick(nameof(TableController.RestartBulkSelected)),
                    UIButtons.Outline("Clear selection").OnClick(nameof(TableController.ClearBulkSelection))
                ),
                new TableComponent()
                    .SetHorizontalScroll(UIScrollMode.Auto)
                    .BindItems<TableBulkAndWaveGroupContext>(static x => x.Fleet, UIBindingScope.Relative)
                    .SetSelectionMode(UISelectionMode.Many)
                    .BindSelectedKeys<TableBulkAndWaveGroupContext>(static x => x.SelectedKeys, UIBindingScope.Relative)
                    .FilterBy(FilterId, IInputComponent.ValueProperty, nameof(DemoDeploymentRow.Service))
                    .SortBy(SortId, IInputComponent.ValueProperty, nameof(DemoDeploymentRow.Service), UIItemsSortDirection.Ascending, UIComparisonOperator.Equal, "service-asc", priority: 0)
                    .SortBy(SortId, IInputComponent.ValueProperty, nameof(DemoDeploymentRow.Service), UIItemsSortDirection.Descending, UIComparisonOperator.Equal, "service-desc", priority: 1)
                    .SortBy(SortId, IInputComponent.ValueProperty, nameof(DemoDeploymentRow.Region), UIItemsSortDirection.Ascending, UIComparisonOperator.Equal, "region-asc", priority: 2)
                    .AddTextColumn("Service", nameof(DemoDeploymentRow.Service), UIGridUnit.Star(1.5), key: "service")
                    .SetRowHeaderColumn("service")
                    .AddTextColumn("Version", nameof(DemoDeploymentRow.Version), UIGridUnit.Star(0.9))
                    .AddTextColumn("Region", nameof(DemoDeploymentRow.Region), UIGridUnit.Star(1.0))
                    .AddTextColumn("Replicas", nameof(DemoDeploymentRow.Replicas), UIGridUnit.Absolute(104), UITextAlignment.End)
                    .AddTextColumn("p95", nameof(DemoDeploymentRow.Latency), UIGridUnit.Absolute(96), UITextAlignment.End)
                    .AddColumn("Status", new TextComponent()
                        .BindBadgeTitle<DemoDeploymentRow>(static x => x.Status, UIBindingScope.Relative)
                        .BindBadgeVariant<DemoDeploymentRow>(static x => x.StatusVariant, UIBindingScope.Relative),
                        UIGridUnit.Absolute(120)
                    )
            ),
            columns: 24,
            context: nameof(TableController.WaveGroup),
            note: "`SetRowHeaderColumn(\"service\")` emits semantic `<th scope=\"row\">` cells; `BindSelectedKeys` syncs multi-row selection two-way with bulk actions."
        );
    }

    private static ContainerComponent CreateCrossTableDropGroup()
        => DemoUI.CreateExample("Cross-table row drag and drop (Staging queue ↔ Production wave)",
            UILayout.Columns(24,
                DemoUI.CreateLabelled("Staging queue", CreateWaveTable(TableBulkAndWaveGroupContext.StagingTableId, nameof(TableBulkAndWaveGroupContext.StagingRows), nameof(TableController.DropIntoStagingQueue))),
                DemoUI.CreateLabelled("Production wave", CreateWaveTable(TableBulkAndWaveGroupContext.ProductionTableId, nameof(TableBulkAndWaveGroupContext.ProductionRows), nameof(TableController.DropIntoProductionWave)))
            ),
            columns: 24,
            context: nameof(TableController.WaveGroup),
            note: "Drag rows between the two tables (`SetDragKind` + `OnDrop`) to promote services from Staging into the active Production rollout wave."
        );

    private static TableComponent CreateWaveTable(string id, string path, string dropCommand)
        => new TableComponent(id)
            .SetHorizontalScroll(UIScrollMode.Auto)
            .BindItems(path, UIBindingScope.Relative)
            .SetSelectionMode(UISelectionMode.Many)
            .SetDraggable(true)
            .SetDragKind(TableBulkAndWaveGroupContext.DragKind)
            .OnDrop(TableBulkAndWaveGroupContext.DragKind, dropCommand)
            .AddTextColumn("Service", nameof(DemoDeploymentRow.Service), UIGridUnit.Star(1.4))
            .AddTextColumn("Version", nameof(DemoDeploymentRow.Version), UIGridUnit.Absolute(96))
            .AddTextColumn("Region", nameof(DemoDeploymentRow.Region), UIGridUnit.Absolute(104));
}
