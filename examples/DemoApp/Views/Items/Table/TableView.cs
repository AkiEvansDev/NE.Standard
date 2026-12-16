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
            .AddTextColumn("Region", nameof(DemoDeploymentRow.Region), UIGridUnit.Auto(min: 88), key: "region")
            .AddTextColumn("Replicas", nameof(DemoDeploymentRow.Replicas), UIGridUnit.Absolute(110), UITextAlignment.End, key: "replicas")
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
            .SetMaxHeight(UILayoutLength.Absolute(200))
            .SetPlacement(1, 1, 24, 1)
        ), contentMinHeight: 280);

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
        // The seven-column typed table across the full width, followed by two balanced pairs of focused behaviour tables.
        => [CreateColumnKindsGroup(), .. DemoUI.CreateColumns([CreateChosenGroup(), CreateGripGroup()], [CreatePressedGroup(), CreateCellListGroup()])];

    protected override IReadOnlyList<DemoComponentTab> CreateExtraTabs()
        => [new DemoComponentTab("styles", "demo.tab.styles", [CreateBulkFilterSortGroup(), CreateCrossTableDropGroup()])];

    /// <summary>
    /// A column is any template bound to the row: a glyph, words, a number against the right edge, a badge, a button; a caption may wear
    /// an icon of its own. The viewer puts the columns in the order they read best, and a narrower screen drops the ones it can spare.
    /// </summary>
    /// <remarks>Named, so the order a viewer drags is kept in the browser between visits, as the widths are.</remarks>
    private static ContainerComponent CreateColumnKindsGroup()
    {
        return DemoUI.CreateExample("Typed columns (text, badge, link, actions)",
            new TableComponent("fleet-columns")
                .SetHorizontalScroll(UIScrollMode.Auto)
                .SetItems(DemoDeploymentRow.CreateDeployments())
                .AddColumn("", new TextComponent()
                    .BindIcon<DemoDeploymentRow>(static x => x.Icon, UIBindingScope.Relative)
                    .SetIconColor(UIThemeColor.Default),
                    UIGridUnit.Absolute(48), UITextAlignment.Center
                )
                .AddTextColumn("Service", nameof(DemoDeploymentRow.Service), key: "service", icon: DemoIcons.Outline(DemoIcons.Server))
                .SetRowHeaderColumn("service")
                .AddTextColumn("Region", nameof(DemoDeploymentRow.Region), UIGridUnit.Auto(min: 96), key: "region", icon: DemoIcons.Outline(DemoIcons.Region))
                .AddTextColumn("Replicas", nameof(DemoDeploymentRow.Replicas), UIGridUnit.Absolute(120), UITextAlignment.End, key: "replicas", icon: DemoIcons.Outline(DemoIcons.Replicas))
                .AddColumn("Status", new TextComponent()
                    .BindBadgeTitle<DemoDeploymentRow>(static x => x.Status, UIBindingScope.Relative)
                    .BindBadgeVariant<DemoDeploymentRow>(static x => x.StatusVariant, UIBindingScope.Relative),
                    UIGridUnit.Absolute(120), key: "status"
                )
                .AddColumn("Runbook", new LinkComponent()
                    .SetTitle("Notes")
                    .SetUrl("/screens/notes")
                    .SetVerticalAlignment(UIAlignment.Center),
                    UIGridUnit.Absolute(84), key: "runbook"
                )
                // The button's click is its own, never the row's: a control inside a row keeps its press.
                .AddColumn("", new ButtonComponent()
                    .SetVariant(UIButtonVariant.Ghost)
                    .SetSize(UISize.Small)
                    .SetIcon(DemoIcons.Outline(DemoIcons.Refresh))
                    .SetTooltip("Restart")
                    .OnClick(nameof(TableController.RestartRow), UIAction.ArgCurrentItemKey("id")),
                    UIGridUnit.Absolute(56), UITextAlignment.End
                )
                // The column a reader watches, its icon in the warning colour.
                .SetColumnIcon("status", DemoIcons.Outline(DemoIcons.Alert), UIThemeColor.Warning)
                .HideColumnBelow("region", UIResponsiveTier.Xxl)
                .HideColumnBelow("replicas", UIResponsiveTier.Md)
                .SetReorderableColumns(true)
                .SetShowColumnSeparators(true),
            columns: 24,
            note: "The icons are the columns' own (`icon:`), drawn before the caption; Status's is set after the column, in a colour of its own (`SetColumnIcon`). Drag a caption to put its column elsewhere (`SetReorderableColumns(true)`): the order is kept in the browser under the table's name. Region gives way below the widest screens and Replicas on a phone (`HideColumnBelow`): narrow the window and they go.",
            context: ActionGroup
        );
    }

    /// <summary>
    /// Rows chosen with the items view's vocabulary: a leading column of checkboxes ticks a row, the header's box ticks them all, and the chosen ground and ink name the chosen ones. A row is
    /// also the control that opens it, so the pointer's wash says so; striped as well, since that is the pair most tables are built from.
    /// </summary>
    private static ContainerComponent CreateChosenGroup()
    {
        return DemoUI.CreateExample("Row selection",
            new TableComponent()
                .SetHorizontalScroll(UIScrollMode.Auto)
                .SetItems(DemoDeploymentRow.CreateDeployments().GetRange(0, 6))
                .AddTextColumn("Service", nameof(DemoDeploymentRow.Service))
                .AddTextColumn("Region", nameof(DemoDeploymentRow.Region))
                .AddTextColumn("Replicas", nameof(DemoDeploymentRow.Replicas), UIGridUnit.Absolute(96), UITextAlignment.End)
                .AddTextColumn("Status", nameof(DemoDeploymentRow.Status), UIGridUnit.Absolute(110))
                .SetSelectionMode(UISelectionMode.Many)
                .SetSelectedKeys(["panel", "status-page"])
                .SetRowHoverable(true)
                .SetStriped(true)
                // The row Enter and a double click open, so the group's line says which one that was and what stayed chosen.
                .OnItemOpenWithItemKey(nameof(TableController.OpenChosenRow)),
            note: "A leading column of checkboxes ticks a row, Shift-clicking a box ticks or clears the range from the last one, and the header's box ticks them all; clicking a row leaves selection alone so Enter or a double click opens it. The pointer's wash answers on a striped row too.",
            context: ChosenGroup
        );
    }

    /// <summary>
    /// Rows that do something on a press without being chosen: a grid to a reader, one stop of the Tab order, Enter or Space on the
    /// keyboard's row running the row's click as the pointer's press does.
    /// </summary>
    private static ContainerComponent CreatePressedGroup()
    {
        return DemoUI.CreateExample("Row click & keyboard grid navigation",
            new TableComponent()
                .SetHorizontalScroll(UIScrollMode.Auto)
                .SetItems(DemoDeploymentRow.CreateDeployments().GetRange(0, 5))
                .AddTextColumn("Service", nameof(DemoDeploymentRow.Service))
                .AddTextColumn("Region", nameof(DemoDeploymentRow.Region))
                .AddTextColumn("Replicas", nameof(DemoDeploymentRow.Replicas), UIGridUnit.Absolute(96), UITextAlignment.End)
                .SetRowHoverable(true)
                .SetResizableColumns(true)
                .OnItemClickWithItemKey(nameof(TableController.OpenPressedRow)),
            note: "Nothing is chosen here: a click on a row, or Enter or Space on the keyboard's cell, runs the row's click. The table is one stop of the Tab order and a grid to the keyboard: the arrows walk its cells, Home and End the row's ends, Ctrl+Home and Ctrl+End the first and last row, Page Up and Page Down a page; Up from the first row goes to the caption of the cell's column, where Shift with Left or Right sizes a column, and Down comes back.",
            context: PressedGroup
        );
    }

    /// <summary>
    /// The same rows moved by a grip in a narrow column before the first (<c>DragHandle</c> at the start), which stays with the pinned
    /// first column; a press on the rest of the row chooses it rather than lifting it.
    /// </summary>
    private static ContainerComponent CreateGripGroup()
    {
        return DemoUI.CreateExample("Row reordering via drag handle",
            new TableComponent()
                .SetHorizontalScroll(UIScrollMode.Auto)
                .BindItems<TableRolloutGroupContext>(static x => x.Rows, UIBindingScope.Relative)
                .AddTextColumn("Service", nameof(DemoDeploymentRow.Service), UIGridUnit.Absolute(160), pinned: true)
                .AddTextColumn("Region", nameof(DemoDeploymentRow.Region), UIGridUnit.Absolute(180))
                .AddTextColumn("Replicas", nameof(DemoDeploymentRow.Replicas), UIGridUnit.Absolute(128), UITextAlignment.End)
                .AddTextColumn("Status", nameof(DemoDeploymentRow.Status), UIGridUnit.Absolute(128))
                .SetSelectionMode(UISelectionMode.One)
                .SetDraggable(true)
                .SetDragHandle(UIDragHandlePlacement.Start)
                .OnItemMoveWithItemKey(nameof(TableController.MoveGripRow)),
            note: "The grip is a column of its own before the author's, not one of them: the columns engine never counts it, and it stays with the pinned Service column as the table scrolls sideways. Only it drags a row; a press on the rest of the row chooses it, and the keyboard moves the chosen row by Alt+Up and Alt+Down. `SetDragHandle(UIDragHandlePlacement.Start)`; the end is the default.",
            context: GripGroup
        );
    }

    /// <summary>
    /// A cell whose template is a list, bound to a collection the row holds: each row shows its own servers, whose names the reader
    /// may select and copy, as a table's words are not by default.
    /// </summary>
    private static ContainerComponent CreateCellListGroup()
    {
        return DemoUI.CreateExample("Nested list inside a cell",
            new TableComponent()
                .SetHorizontalScroll(UIScrollMode.Auto)
                .SetItems(
                [
                    new DemoServiceServers { Id = "billing", Service = "Billing", Servers = { new TextItem { Id = "api-eu-west-1", Title = "api-eu-west-1" }, new TextItem { Id = "api-eu-west-2", Title = "api-eu-west-2" }, new TextItem { Id = "db-eu-west-1", Title = "db-eu-west-1" } } },
                    new DemoServiceServers { Id = "dns", Service = "DNS", Servers = { new TextItem { Id = "web-eu-west-1", Title = "web-eu-west-1" } } },
                    new DemoServiceServers { Id = "metrics", Service = "Metrics", Servers = { new TextItem { Id = "api-us-east-1", Title = "api-us-east-1" }, new TextItem { Id = "db-us-east-2", Title = "db-us-east-2" } } }
                ])
                .AddTextColumn("Service", nameof(DemoServiceServers.Service), UIGridUnit.Absolute(120))
                .AddColumn("Servers", new ItemsViewComponent()
                    .BindItems<DemoServiceServers>(static x => x.Servers, UIBindingScope.Relative)
                    .SetOrientation(UIOrientation.Horizontal)
                    .SetLayoutType(UIItemsLayoutType.Wrap)
                    .SetSpacing(4)
                    // Stretched to the cell's line, a list starts its chips at the line's top, above the row's other words.
                    .SetVerticalAlignment(UIAlignment.Center)
                    .SetTemplate(new TextComponent()
                        .BindBadgeTitle<TextItem>(static x => x.Title, UIBindingScope.Relative)
                        .SetBadgeVariant(UIBadgeVariant.Surface)
                    )
                )
                .SetTextSelectable(true),
            note: "The list in the column's template is bound to the row's own collection, so every row lists its servers and no other's. A table's words are not selected by default; `SetTextSelectable(true)` lets the reader select and copy these."
        );
    }

    private static ContainerComponent CreateBulkFilterSortGroup()
    {
        const string FilterId = "demo-table-bulk-filter";
        const string SortId = "demo-table-bulk-sort";

        return DemoUI.CreateExample("Client FilterBy + SortBy & live BindSelectedKeys bulk actions",
            UILayout.Stack(12,
                UILayout.Row(12)
                    .AddChild(new TextInputComponent(FilterId)
                        .SetAppearance(UIInputAppearance.Filled)
                        .SetTitle("Filter services")
                        .SetPlaceholder("Type DNS or Billing")
                        .SetWidth(UILayoutLength.Absolute(200))
                    )
                    .AddChild(new SelectComponent(SortId)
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
                    )
                    .AddChild(UIButtons.Primary("Mark selected healthy")
                        .SetVerticalAlignment(UIAlignment.End)
                        .SetMargin(UIThickness.All(0, 0, 0, 2))
                        .OnClick(nameof(TableController.RestartBulkSelected))
                    )
                    .AddChild(UIButtons.Ghost("Clear selection")
                        .SetVerticalAlignment(UIAlignment.End)
                        .SetMargin(UIThickness.All(0, 0, 0, 2))
                        .OnClick(nameof(TableController.ClearBulkSelection))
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
                    .AddTextColumn("Service", nameof(DemoDeploymentRow.Service), key: "service")
                    .SetRowHeaderColumn("service")
                    .AddTextColumn("Region", nameof(DemoDeploymentRow.Region))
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
            .AddTextColumn("Service", nameof(DemoDeploymentRow.Service))
            .AddTextColumn("Region", nameof(DemoDeploymentRow.Region), UIGridUnit.Absolute(110));
}
