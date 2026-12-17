using System.Collections.Generic;
using DemoApp.Controllers.Base;
using DemoApp.Controllers.Items.Pager;
using DemoApp.Views.Base;

namespace DemoApp.Views.Items.Pager;

/// <summary>
/// One pager over a paged list and every property that can be bound to it; then a page of cards, and the compact look a narrow
/// column wears.
/// </summary>
/// <remarks>
/// The pager is aimed at its list by the list's id and reads the list's window; the list is what pages (<c>BindSource</c> and
/// <c>SetPaging</c>), so its <c>Paging</c> is among the options too — turned off, the list scrolls and the pager hides. The fleet is
/// made up a window at a time, so every page is the source's answer, not a slice of something the page holds. A paged table, its page
/// in the address, is the large lists' page.
/// </remarks>
internal sealed class PagerView : DemoComponentView, IUIViewDefinition
{
    private const string MainGroup = nameof(DemoStandardController.MainGroup);
    private const string PagerGroup = nameof(PagerController.PagerGroup);
    private const string PreviewListId = "pager-preview-list";
    private const string CardsId = "pager-cards";
    private const string NarrowId = "pager-narrow";
    private const string TableId = "pager-fleet-table";
    private const string DarkListId = "pager-dark-list";

    public static string ViewKey => "demo.items.pager";

    protected override string ComponentRoute => "/items/pager";
    protected override string Header => "demo.items.pager.header";
    protected override string HeaderDescription => "demo.items.pager.description";
    protected override (string Route, string Title)? ComposedIn => ("/mechanisms/lists", "demo.nav.mechanisms.lists");

    protected override ContainerComponent CreatePreview()
        => DemoUI.CreatePreview(frame => frame
            .AddChild(new ItemsViewComponent(PreviewListId)
                .BindSource<PagerController>(static x => x.Preview)
                .SetWindowSize(5)
                .BindPaging<PagerController>(static x => x.PagerGroup.Paging)
                .SetSpacing(4)
                .VerticalScrollOnly()
                .SetMaxHeight(UILayoutLength.Absolute(260))
                .SetTemplate(ServerRow())
                .SetPlacement(1, 1, 24, 1)
            )
            .AddChild(new PagerComponent()
                .SetTarget(PreviewListId)
                .SetPageSizes([5, 10, 20])
                .BindMode<PagerController>(static x => x.PagerGroup.Mode)
                .BindStandard()
                .SetPlacement(1, 2, 24, 1)
            ), contentMinHeight: 340);

    /// <summary>A server as a row of a list: its role's glyph, its name over where it runs, its status at the end.</summary>
    private static TextComponent ServerRow()
        => new TextComponent()
            .BindIcon<TextItem>(static x => x.Icon, UIBindingScope.Relative)
            .SetIconColor(UIThemeColor.Muted)
            .BindTitle<TextItem>(static x => x.Title, UIBindingScope.Relative)
            .AsBody()
            .BindDescription<TextItem>(static x => x.Description, UIBindingScope.Relative)
            .SetDescriptionColor(UIThemeColor.Muted)
            .BindBadgeTitle<TextItem>(static x => x.BadgeTitle, UIBindingScope.Relative)
            .BindBadgeVariant<TextItem>(static x => x.BadgeVariant, UIBindingScope.Relative)
            .SetBadgePlacement(UITextBadgePlacement.Trailing);

    protected override ContainerComponent CreateOptions()
        => DemoUI.CreateOptions(
            DemoUI.CreateOptionSection(MainGroup, "Standard"),
            DemoUI.CreateOptionSection(PagerGroup, "Pager")
        );

    protected override IVisualComponent[] CreateExamples()
        => [CreateCardsGroup(), CreatePagedTableGroup(), CreateNarrowGroup()];

    protected override IReadOnlyList<DemoComponentTab> CreateExtraTabs()
        => [new DemoComponentTab("styles", "demo.tab.styles", [CreateDarkPagerGroup()])];

    /// <summary>
    /// A page of cards: the wrap lays out the window, and the pager under it turns it; the sizes are the viewer's to choose.
    /// </summary>
    private static ContainerComponent CreateCardsGroup()
    {
        return DemoUI.CreateExample("A page of cards",
            UILayout.Stack(12)
                .AddChild(new ItemsViewComponent(CardsId)
                    .BindSource<PagerController>(static x => x.Cards)
                    .SetWindowSize(8)
                    .SetPaging(true)
                    .SetLayoutType(UIItemsLayoutType.Wrap)
                    .SetSpacing(12)
                    .SetRowHoverable(true)
                    .SetTemplate(new SurfaceComponent()
                        .SetSurface(UISurfaceStyle.Surface)
                        .SetWidth(UIResponsive<UILayoutLength>.Create(UILayoutLength.Fill(), sm: UILayoutLength.Absolute(280)))
                        .SetContent(new TextComponent()
                            .BindIcon<TextItem>(static x => x.Icon, UIBindingScope.Relative)
                            .SetIconColor(UIThemeColor.Default)
                            .BindTitle<TextItem>(static x => x.Title, UIBindingScope.Relative)
                            .AsBody()
                            .BindDescription<TextItem>(static x => x.Description, UIBindingScope.Relative)
                            .SetDescriptionColor(UIThemeColor.Muted)
                            .BindBadgeTitle<TextItem>(static x => x.BadgeTitle, UIBindingScope.Relative)
                            .BindBadgeVariant<TextItem>(static x => x.BadgeVariant, UIBindingScope.Relative)
                        )
                    )
                )
                .AddChild(new PagerComponent()
                    .SetTarget(CardsId)
                    .SetPageSizes([8, 16, 32])
                    .SetHorizontalAlignment(UIAlignment.Center)
                ),
            note: "`SetTarget` links the pager to a windowed `ItemsViewComponent` by id; page size persists per browser and Page Up / Page Down turn pages.",
            columns: 24
        );
    }

    /// <summary>
    /// Compact mode (<c>UIPagerMode.Compact</c>) inside a realistic sidebar list paired with a summary panel.
    /// </summary>
    private static ContainerComponent CreateNarrowGroup()
    {
        return DemoUI.CreateExample("Compact pager in a sidebar pane",
            new ContainerComponent()
                .SetSpacing(16)
                .SetColumn(1, UIGridUnit.Star(), md: UIGridUnit.Absolute(360))
                .AddChild(new CardComponent()
                    .ConfigureDefaultHeader(header => header
                        .SetIcon(DemoIcons.Outline(DemoIcons.Server))
                        .SetTitle("Fleet hosts")
                        .SetDescription("812 servers across 5 regions")
                    )
                    .SetContent(new ItemsViewComponent(NarrowId)
                        .BindSource<PagerController>(static x => x.Narrow)
                        .SetWindowSize(20)
                        .SetPaging(true)
                        .VerticalScrollOnly()
                        .SetScrollFade(true)
                        .SetHeight(UILayoutLength.Absolute(260))
                        .SetTemplate(ServerRow())
                    )
                    .SetFooter(new PagerComponent()
                        .SetTarget(NarrowId)
                        .SetMode(UIPagerMode.Compact)
                        .SetHorizontalAlignment(UIAlignment.End)
                    )
                    .SetPlacement(1, 1, 24, 1, md: UIGridPlacement.At(1, 1, 1, 1))
                )
                .AddChild(new CardComponent()
                    .SetSurface(UISurfaceStyle.Surface)
                    .SetVerticalAlignment(UIAlignment.Start)
                    .ConfigureDefaultHeader(header => header
                        .SetIcon(DemoIcons.Outline(DemoIcons.LayoutDashboard))
                        .SetTitle("When to use Compact mode")
                        .SetDescription("Sidebar explorers, drawers and mobile viewports")
                    )
                    .SetContent(UILayout.Stack(10,
                        new ParagraphComponent()
                            .SetDescription("Compact mode shows only the active row range (`1–20 of 812`) between Previous and Next buttons so narrow sidebars stay uncluttered.")
                            .SetDescriptionType(UITextAppearance.Body)
                            .SetDescriptionColor(UIThemeColor.Muted),
                        UIDetails.List(("Desktop mode", "Compact (explicit)"), ("Phone fallback", "Automatic below sm"), ("Window size", "20 rows per fetch"))
                    ))
                    .SetPlacement(1, 2, 24, 1, md: UIGridPlacement.At(2, 1, 23, 1))
                ),
            columns: 24,
            note: "`SetMode(UIPagerMode.Compact)` keeps pagination tight inside narrow sidebars; on phones every pager switches to compact automatically."
        );
    }

    private static ContainerComponent CreatePagedTableGroup()
        => DemoUI.CreateExample("Paged TableComponent (10 / 20 / 50)",
            UILayout.Stack(10)
                .AddChild(new TableComponent(TableId)
                    .BindSource<PagerController>(static x => x.TableFleet)
                    .SetWindowSize(10)
                    .SetPaging(true)
                    .SetStriped(true)
                    .SetRowHoverable(true)
                    .SetHorizontalScroll(UIScrollMode.Auto)
                    .AddTextColumn("Host", nameof(DemoFleetTableRow.Host), UIGridUnit.Star(1.4, min: 150))
                    .AddTextColumn("Region", nameof(DemoFleetTableRow.Region), UIGridUnit.Star(1.2, min: 124))
                    .AddTextColumn("Plan", nameof(DemoFleetTableRow.Plan), UIGridUnit.Star(0.8, min: 96))
                    .AddTextColumn("CPU", nameof(DemoFleetTableRow.Cpu), UIGridUnit.Absolute(96), UITextAlignment.End)
                    .AddColumn("State", new TextComponent()
                        .BindBadgeTitle<DemoFleetTableRow>(static x => x.State, UIBindingScope.Relative)
                        .BindBadgeVariant<DemoFleetTableRow>(static x => x.StateVariant, UIBindingScope.Relative),
                        UIGridUnit.Absolute(128)
                    )
                )
                .AddChild(new PagerComponent()
                    .SetTarget(TableId)
                    .SetPageSizes([10, 20, 50])
                    .SetHorizontalAlignment(UIAlignment.End)
                ),
            columns: 24,
            note: "`PagerComponent` targets `TableComponent` identically to `ItemsViewComponent`; switching page size fetches a fresh window of 10, 20 or 50 rows."
        );

    private static ContainerComponent CreateDarkPagerGroup()
        => DemoUI.CreateExample("Dark theme island & page-size toolbar",
            DemoUI.CreateDarkIsland(UILayout.Stack(12,
                new ItemsViewComponent(DarkListId)
                    .BindSource<PagerController>(static x => x.DarkFleet)
                    .SetWindowSize(6)
                    .SetPaging(true)
                    .SetSpacing(4)
                    .SetTemplate(ServerRow()),
                new PagerComponent()
                    .SetTarget(DarkListId)
                    .SetPageSizes([6, 12, 24])
                    .SetHorizontalAlignment(UIAlignment.End)
            )),
            columns: 24
        );
}
