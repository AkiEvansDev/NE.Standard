using System.Collections.Generic;
using DemoApp.Controllers.Mechanisms;
using DemoApp.Views.Base;

namespace DemoApp.Views.Mechanisms;

/// <summary>
/// What a list does once it is too big to hold: two thousand rows held whole but drawn a few at a time, as rows and as tiles, and
/// filtered in the page, a hundred thousand the server never sends whole — in a list, filtered on the server, in a table scrolled and
/// in one paged — and a window of rows each carrying fields of its own; one behaviour to a section.
/// </summary>
/// <remarks>
/// What differs from the component pages is where the items come from, which is a story rather than a property. The page is words,
/// not samples: every title, note, caption and line is a key, in each of the demo's languages; the rows are data.
/// </remarks>
internal sealed class ListsView : DemoMechanismView, IUIViewDefinition
{
    private const string Words = "demo.mechanisms.lists.";

    /// <summary>Id of the field the page-side filter names; unbound, since the rule runs in the browser over the values it holds.</summary>
    private const string LocalFilterId = "lists-local-filter";

    /// <summary>Id of the field the server-side filter names; bound, since the rule resolves on the server.</summary>
    private const string ServerFilterId = "lists-server-filter";

    /// <summary>Id of the paged table, which its pager is aimed at.</summary>
    private const string PagedListId = "lists-paged";
    private const string LedgerFilterId = "lists-ledger-filter";
    private const string LedgerSortId = "lists-ledger-sort";

    public static string ViewKey => "demo.mechanisms.lists";

    protected override string ComponentRoute => "/mechanisms/lists";
    protected override string Header => "demo.mechanisms.lists.header";
    protected override string HeaderDescription => "demo.mechanisms.lists.description";

    // Organised into two query-synced tabs: client & server scaling first (preserving default route hosts and `?page=`), then live source mutations, aggregates and cursors.
    protected override void DrawContent(WrapPanelComponent container)
    {
        TabsComponent tabs = new TabsComponent()
            .SetAddressKey("tab")
            .SetPlacement(1, 1, 24, 1)
            .AddTab("scaling", Words + "tab.scaling", DemoUI.CreateTabPanel(
            [
                CreateLocalGroup(),
                CreateLocalFilterGroup(),
                CreateLocalTilesGroup(),
                CreateWindowGroup(),
                CreateServerFilterGroup(),
                CreateTableGroup(),
                CreatePagedGroup(),
                CreateChecklistGroup()
            ]))
            .AddTab("mutations", Words + "tab.mutations", DemoUI.CreateTabPanel(
            [
                CreateMutationsGroup(),
                CreateCursorGroup(),
                CreateAggregatesGroup()
            ]));

        _ = container.AddChild(tabs);
    }

    private static ContainerComponent CreateLocalGroup()
        => DemoUI.CreateExample(Words + "local.title",
            new SurfaceComponent()
                .SetPadding(UIThickness.Uniform(4))
                .SetContent(new ItemsViewComponent()
                    .BindItems<ListsController>(static x => x.LocalRows)
                    .Virtualized()
                    .VerticalScrollOnly()
                    .SetHeight(UILayoutLength.Absolute(260))
                    .SetTemplate(CreateRowTemplate())
                ),
            note: Words + "local.note",
            context: nameof(ListsController.LocalGroup),
            initControls: controls => DemoUI.InitControls(controls, new Dictionary<string, string>
            {
                [Words + "local.add"] = nameof(ListsController.AddLocalRow)
            }),
            // A row needs the group's width: beside a column of controls its detail is cut short.
            controlsBelow: true,
            controller: [DemoCode.Of<DemoRowItem>(), DemoCode.Of<ListsController>(nameof(ListsController.LocalGroup), nameof(ListsController.LocalRows), nameof(ListsController.AddLocalRow))],
            words: true
        );

    /// <summary>A row's name and its detail, the template every list on the page shares.</summary>
    private static StackPanelComponent CreateRowTemplate()
        => new StackPanelComponent()
            .SetOrientation(UIOrientation.Horizontal)
            .SetSpacing(12)
            // A row's name in the body role: a bare text is a heading, too loud for one line of a list.
            .AddChild(new TextComponent()
                .BindTitle<DemoRowItem>(static x => x.Title, UIBindingScope.Relative)
                .AsBody()
                .SetWidth(UILayoutLength.Absolute(120))
                .SetMargin(UIThickness.All(8, 4, 0, 4))
            )
            .AddChild(new TextComponent()
                .BindTitle<DemoRowItem>(static x => x.Detail, UIBindingScope.Relative)
                .SetTitleType(UITextAppearance.Caption)
                .SetTitleColor(UIThemeColor.FromStyle(UIColorStyle.Muted))
                .SetMargin(UIThickness.All(0, 4, 8, 4))
            );

    private static ContainerComponent CreateLocalFilterGroup()
        => DemoUI.CreateExample(Words + "local-filter.title",
            new SurfaceComponent()
                .SetPadding(UIThickness.Uniform(12))
                .SetContent(UILayout.Stack(8)
                    .AddChild(new TextInputComponent(LocalFilterId)
                        .SetAppearance(UIInputAppearance.Filled)
                        .SetTitle("demo.mechanisms.lists.filter")
                        .SetDebounceMilliseconds(150)
                    )
                    .AddChild(new ItemsViewComponent()
                        .BindItems<ListsController>(static x => x.LocalRows)
                        .Virtualized()
                        .FilterBy(LocalFilterId, IInputComponent.ValueProperty, nameof(DemoRowItem.Title))
                        .VerticalScrollOnly()
                        .SetHeight(UILayoutLength.Absolute(220))
                        .SetTemplate(CreateRowTemplate())
                    )
                ),
            note: Words + "local-filter.note",
            controller: [DemoCode.Of<ListsController>(nameof(ListsController.LocalRows))],
            words: true
        );

    /// <summary>The same rows as tiles: a wrapping host keeps only the lines in view, as many tiles to a line as fit it.</summary>
    private static ContainerComponent CreateLocalTilesGroup()
        => DemoUI.CreateExample(Words + "tiles.title",
            new SurfaceComponent()
                .SetPadding(UIThickness.Uniform(12))
                .SetContent(new ItemsViewComponent()
                    .BindItems<ListsController>(static x => x.LocalRows)
                    .Virtualized()
                    .SetLayoutType(UIItemsLayoutType.Wrap)
                    .SetSpacing(8)
                    .VerticalScrollOnly()
                    .SetHeight(UILayoutLength.Absolute(240))
                    .SetTemplate(new SurfaceComponent()
                        .SetSurface(UISurfaceStyle.Tinted)
                        .SetBorderThickness(UIThickness.Uniform(0))
                        .SetPadding(UIThickness.Uniform(8))
                        .SetWidth(UILayoutLength.Absolute(96))
                        .SetHeight(UILayoutLength.Absolute(56))
                        .SetContent(new TextComponent()
                            .BindTitle<DemoRowItem>(static x => x.Title, UIBindingScope.Relative)
                            .SetTitleType(UITextAppearance.Caption)
                        )
                    )
                ),
            columns: 24,
            note: Words + "tiles.note",
            controller: [DemoCode.Of<ListsController>(nameof(ListsController.LocalRows))],
            words: true
        );

    private static ContainerComponent CreateWindowGroup()
        => DemoUI.CreateExample(Words + "window.title",
            new SurfaceComponent()
                .SetPadding(UIThickness.Uniform(4))
                .SetContent(new ItemsViewComponent()
                    .BindSource<ListsController>(static x => x.Rows)
                    .SetWindowSize(50)
                    .VerticalScrollOnly()
                    .SetHeight(UILayoutLength.Absolute(260))
                    .SetTemplate(CreateRowTemplate())
                ),
            note: Words + "window.note",
            context: nameof(ListsController.RowsGroup),
            initControls: controls => DemoUI.InitControls(controls, new Dictionary<string, string>
            {
                [Words + "window.jump"] = nameof(ListsController.JumpToMiddleAsync),
                [Words + "window.start"] = nameof(ListsController.BackToStartAsync)
            }),
            controlsBelow: true,
            controller: [DemoCode.Of<DemoRowsSource>(nameof(DemoRowsSource.TotalRows), nameof(DemoRowsSource.Latency), "GetWindowAsync"), DemoCode.Of<ListsController>(nameof(ListsController.RowsGroup), nameof(ListsController.Rows), "OnInitializeAsync", nameof(ListsController.JumpToMiddleAsync), nameof(ListsController.BackToStartAsync))],
            words: true
        );

    private static ContainerComponent CreateServerFilterGroup()
        => DemoUI.CreateExample(Words + "server-filter.title",
            new SurfaceComponent()
                .SetPadding(UIThickness.Uniform(12))
                .SetContent(UILayout.Stack(8)
                    .AddChild(new TextInputComponent(ServerFilterId)
                        .SetAppearance(UIInputAppearance.Filled)
                        .SetTitle("demo.mechanisms.lists.filter")
                        .BindValue<ListsController>(static x => x.RowsFilter)
                    )
                    .AddChild(new ItemsViewComponent()
                        .BindSource<ListsController>(static x => x.FilteredRows)
                        .SetWindowSize(50)
                        .FilterBy(ServerFilterId, IInputComponent.ValueProperty, nameof(DemoRowItem.Title))
                        .VerticalScrollOnly()
                        .SetHeight(UILayoutLength.Absolute(220))
                        .SetTemplate(CreateRowTemplate())
                    )
                ),
            note: Words + "server-filter.note",
            controller: [DemoCode.Of<DemoRowsSource>("Match", "KeyOf", "Matches"), DemoCode.Of<ListsController>(nameof(ListsController.RowsFilter), nameof(ListsController.FilteredRows))],
            words: true
        );

    private static ContainerComponent CreateTableGroup()
        => DemoUI.CreateExample(Words + "table.title",
            new TableComponent("lists-table")
                .SetHorizontalScroll(UIScrollMode.Auto)
                .BindSource<ListsController>(static x => x.TableRows)
                .AddTextColumn("demo.mechanisms.lists.table.row", nameof(DemoRowItem.Title), UIGridUnit.Absolute(160))
                .AddTextColumn("demo.mechanisms.lists.table.detail", nameof(DemoRowItem.Detail))
                .SetResizableColumns(true)
                .SetShowColumnSeparators(true)
                .SetMaxHeight(UILayoutLength.Absolute(300)),
            note: Words + "table.note",
            controller: [DemoCode.Of<ListsController>(nameof(ListsController.TableRows))],
            words: true
        );

    /// <summary>A table paged rather than scrolled: the pager under it asks the source for a page, as it would a list's.</summary>
    private static ContainerComponent CreatePagedGroup()
        => DemoUI.CreateExample(Words + "paged.title",
            UILayout.Stack(8)
                .AddChild(new TableComponent(PagedListId)
                    .BindSource<ListsController>(static x => x.PagedRows)
                    .SetWindowSize(ListsController.PageSize)
                    .SetPaging(true)
                    .SetHorizontalScroll(UIScrollMode.Auto)
                    .AddTextColumn("demo.mechanisms.lists.table.row", nameof(DemoRowItem.Title), UIGridUnit.Absolute(160))
                    .AddTextColumn("demo.mechanisms.lists.table.detail", nameof(DemoRowItem.Detail))
                    .SetMaxHeight(UILayoutLength.Absolute(300))
                )
                .AddChild(new PagerComponent()
                    .SetTarget(PagedListId)
                    .SetHorizontalAlignment(UIAlignment.End)
                ),
            note: Words + "paged.note",
            context: nameof(ListsController.PagedGroup),
            controller: [DemoCode.Of<DemoRowsSource>(nameof(DemoRowsSource.WindowRead)), DemoCode.Of<ListsController>(nameof(ListsController.PageSize), nameof(ListsController.PagedGroup), nameof(ListsController.PagedRows), "OnNavigatedAsync", "WritePageAsync")],
            words: true
        );

    /// <summary>The checklists are a source's window: the field writes its draft back through the source, and the row's Enter reads it there.</summary>
    private static ContainerComponent CreateChecklistGroup()
        => DemoUI.CreateExample(Words + "checklist.title",
            new ItemsViewComponent()
                .BindSource<ListsController>(static x => x.Checklists)
                .SetSpacing(12)
                .SetTemplate(new SurfaceComponent()
                    .SetContent(UILayout.Stack(6)
                        .AddChild(new TextComponent()
                            .BindTitle<DemoChecklist>(static x => x.Title, UIBindingScope.Relative)
                            .SetTitleType(UITextAppearance.Subtitle)
                        )
                        .AddChild(new ItemsViewComponent()
                            .BindItems<DemoChecklist>(static x => x.Lines, UIBindingScope.Relative)
                            .SetSpacing(2)
                            .SetShowEmptyTemplate(false)
                            .SetTemplate(new TextComponent()
                                .SetIcon(DemoIcons.Check)
                                .SetIconColor(UIThemeColor.Muted)
                                .BindTitle<TextItem>(static x => x.Title, UIBindingScope.Relative)
                                .AsBody()
                            )
                        )
                        // Ghost, as a field in a list's row is: the next line of the list rather than a box under it.
                        .AddChild(new TextInputComponent()
                            .SetAppearance(UIInputAppearance.Ghost)
                            .SetSize(UISize.Small)
                            .SetPlaceholder(UIPhrase.Of("demo.inputs.text-input.checklist.placeholder"))
                            .BindValue<DemoChecklist>(static x => x.Draft, UIBindingScope.Relative, UIBindingMode.TwoWay)
                            .OnEnter(nameof(ListsController.AddChecklistLine), UIAction.ArgCurrentItemKey("id"))
                            .SetTrailingAction(new ButtonComponent()
                                .SetVariant(UIButtonVariant.Ghost)
                                .SetIcon(DemoIcons.Outline(DemoIcons.Add))
                                .SetTooltip(UIPhrase.Of("demo.inputs.text-input.checklist.add"))
                                .OnClick(nameof(ListsController.AddChecklistLine), UIAction.ArgCurrentItemKey("id"))
                            )
                        )
                        .AddChild(new ItemsViewComponent()
                            .BindItems<DemoChecklist>(static x => x.Comments, UIBindingScope.Relative)
                            .SetSpacing(2)
                            .SetShowEmptyTemplate(false)
                            // A paragraph, not a text: a comment keeps the lines Shift+Enter broke it into.
                            .SetTemplate(new ParagraphComponent()
                                .SetIcon(DemoIcons.MessageSquare)
                                .SetIconColor(UIThemeColor.Muted)
                                .BindDescription<TextItem>(static x => x.Title, UIBindingScope.Relative)
                                .SetDescriptionType(UITextAppearance.Body)
                            )
                        )
                        .AddChild(new TextAreaComponent()
                            .SetAppearance(UIInputAppearance.Ghost)
                            .SetSize(UISize.Small)
                            .SetRows(1)
                            .SetAutoGrow(4)
                            .SetPlaceholder(UIPhrase.Of("demo.inputs.text-input.checklist.comment"))
                            .BindValue<DemoChecklist>(static x => x.CommentDraft, UIBindingScope.Relative, UIBindingMode.TwoWay)
                            .OnEnter(nameof(ListsController.AddChecklistComment), UIAction.ArgCurrentItemKey("id"))
                        )
                    )
                ),
            note: Words + "checklist.note",
            columns: 24,
            context: nameof(ListsController.ChecklistGroup),
            controller: [DemoCode.Of<DemoChecklist>(), DemoCode.Of<DemoChecklistSource>(), DemoCode.Of<ListsController>(nameof(ListsController.ChecklistGroup), nameof(ListsController.Checklists), nameof(ListsController.AddChecklistLine), nameof(ListsController.AddChecklistComment))],
            words: true
        );

    private static ContainerComponent CreateMutationsGroup()
        => DemoUI.CreateExample(Words + "mutations.title",
            new SurfaceComponent()
                .SetPadding(UIThickness.Uniform(4))
                .SetContent(new ItemsViewComponent()
                    .BindSource<ListsController>(static x => x.LiveFeed)
                    .SetWindowSize(20)
                    .VerticalScrollOnly()
                    .SetHeight(UILayoutLength.Absolute(240))
                    .SetTemplate(CreateRowTemplate())
                ),
            note: Words + "mutations.note",
            columns: 24,
            context: nameof(ListsController.MutationsGroup),
            initControls: controls => DemoUI.InitControls(controls, new Dictionary<string, string>
            {
                [Words + "mutations.prepend"] = nameof(ListsController.PrependFeedRow),
                [Words + "mutations.append"] = nameof(ListsController.AppendFeedRow),
                [Words + "mutations.replace"] = nameof(ListsController.ReplaceFeedTop),
                [Words + "mutations.remove"] = nameof(ListsController.RemoveFeedTop),
                [Words + "mutations.invalidate"] = nameof(ListsController.InvalidateFeed)
            }),
            controller: [DemoCode.Of<DemoLiveFeedSource>(), DemoCode.Of<ListsController>(nameof(ListsController.LiveFeed), nameof(ListsController.PrependFeedRow), nameof(ListsController.ReplaceFeedTop), nameof(ListsController.RemoveFeedTop), nameof(ListsController.InvalidateFeed))],
            words: true
        );

    private static ContainerComponent CreateCursorGroup()
        => DemoUI.CreateExample(Words + "cursor.title",
            new SurfaceComponent()
                .SetPadding(UIThickness.Uniform(4))
                .SetContent(new ItemsViewComponent()
                    .BindSource<ListsController>(static x => x.CursorRows)
                    .SetWindowSize(30)
                    .VerticalScrollOnly()
                    .SetHeight(UILayoutLength.Absolute(240))
                    .SetTemplate(CreateRowTemplate())
                ),
            note: Words + "cursor.note",
            columns: 24,
            controller: [DemoCode.Of<DemoCursorSource>(), DemoCode.Of<ListsController>(nameof(ListsController.CursorRows))],
            words: true
        );

    private static ContainerComponent CreateAggregatesGroup()
        => DemoUI.CreateExample(Words + "aggregates.title",
            UILayout.Stack(10)
                .AddChild(UILayout.Row(12)
                    .AddChild(new TextInputComponent(LedgerFilterId)
                        .SetAppearance(UIInputAppearance.Filled)
                        .SetTitle("demo.mechanisms.lists.filter")
                        .SetWidth(UILayoutLength.Absolute(200))
                        .BindValue<ListsController>(static x => x.LedgerFilter)
                    )
                    .AddChild(new SelectComponent(LedgerSortId)
                        .SetAppearance(UIInputAppearance.Filled)
                        .SetTitle(Words + "aggregates.sort")
                        .SetWidth(UILayoutLength.Absolute(200))
                        .SetOptions(
                        [
                            new OptionItem { Id = "amount-desc", Title = Words + "aggregates.sort.high" },
                            new OptionItem { Id = "amount-asc", Title = Words + "aggregates.sort.low" },
                            new OptionItem { Id = "code-asc", Title = Words + "aggregates.sort.code" }
                        ])
                        .BindValue<ListsController>(static x => x.LedgerSort)
                    )
                    .AddChild(new BadgeComponent()
                        .SetVerticalAlignment(UIAlignment.End)
                        .SetMargin(UIThickness.All(0, 0, 0, 8))
                        .SetVariant(UIBadgeVariant.Primary)
                        .BindTitle<ListsController>(static x => x.LedgerRows.Summary)
                    )
                )
                .AddChild(new TableComponent("lists-ledger-table")
                    .BindSource<ListsController>(static x => x.LedgerRows)
                    .SetWindowSize(20)
                    .SetHorizontalScroll(UIScrollMode.Auto)
                    .FilterBy(LedgerFilterId, IInputComponent.ValueProperty, nameof(DemoLedgerRow.Region))
                    .SortBy(LedgerSortId, IInputComponent.ValueProperty, nameof(DemoLedgerRow.AmountEuros), UIItemsSortDirection.Descending, UIComparisonOperator.Equal, "amount-desc", priority: 0)
                    .SortBy(LedgerSortId, IInputComponent.ValueProperty, nameof(DemoLedgerRow.AmountEuros), UIItemsSortDirection.Ascending, UIComparisonOperator.Equal, "amount-asc", priority: 1)
                    .SortBy(LedgerSortId, IInputComponent.ValueProperty, nameof(DemoLedgerRow.Code), UIItemsSortDirection.Ascending, UIComparisonOperator.Equal, "code-asc", priority: 2)
                    .AddTextColumn(Words + "aggregates.col.code", nameof(DemoLedgerRow.Code), UIGridUnit.Star(1.2, min: 160))
                    .AddTextColumn(Words + "aggregates.col.region", nameof(DemoLedgerRow.Region), UIGridUnit.Star(1.0, min: 140))
                    .AddTextColumn(Words + "aggregates.col.amount", nameof(DemoLedgerRow.AmountFormatted), UIGridUnit.Star(1.0, min: 140), UITextAlignment.End)
                    .SetMaxHeight(UILayoutLength.Absolute(260))
                ),
            columns: 24,
            note: Words + "aggregates.note",
            controller: [DemoCode.Of<DemoLedgerRow>(), DemoCode.Of<DemoLedgerSource>(), DemoCode.Of<ListsController>(nameof(ListsController.LedgerFilter), nameof(ListsController.LedgerSort), nameof(ListsController.LedgerRows))],
            words: true
        );
}
