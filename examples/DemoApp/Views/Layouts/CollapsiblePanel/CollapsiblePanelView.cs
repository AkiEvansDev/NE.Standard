using System.Collections.Generic;
using DemoApp.Controllers.Base;
using DemoApp.Controllers.Layouts.CollapsiblePanel;
using DemoApp.Views.Base;

namespace DemoApp.Views.Layouts.CollapsiblePanel;

/// <summary>
/// One panel and every property that can be bound to it; then the places a panel folds from: the three edges of a workspace,
/// a band across the top of a screen, and a side panel with no switch of its own, opened from a button of the page's.
/// </summary>
/// <remarks>
/// Four panes because <c>Side</c> is not bindable; the viewer's own switch and the <c>Expanded</c> row may disagree. Every
/// example panel sits in a <c>UIGridUnit.Auto</c> track, which is what lets the content beside it move when it folds.
/// </remarks>
internal sealed class CollapsiblePanelView : DemoComponentView, IUIViewDefinition
{
    private const string MainGroup = nameof(DemoStandardController.MainGroup);
    private const string PanelGroup = nameof(CollapsiblePanelController.PanelGroup);
    private const string BorderGroup = nameof(CollapsiblePanelController.BorderGroup);
    private const string DetailsGroup = nameof(CollapsiblePanelController.DetailsGroup);
    private const string WorkspaceGroup = nameof(CollapsiblePanelController.WorkspaceGroup);

    public static string ViewKey => "demo.layouts.collapsible-panel";

    protected override string ComponentRoute => "/layouts/collapsible-panel";
    protected override string Header => "demo.layouts.collapsible-panel.header";
    protected override string HeaderDescription => "demo.layouts.collapsible-panel.description";

    protected override ContainerComponent CreatePreview()
        => DemoUI.CreatePreview(640,
            ("Left", frame => frame.AddChild(Bind(new CollapsiblePanelComponent("demo-panel-left"), UISide.Left))),
            ("Right", frame => frame.AddChild(Bind(new CollapsiblePanelComponent("demo-panel-right"), UISide.Right))),
            ("Top", frame => frame.AddChild(Bind(new CollapsiblePanelComponent("demo-panel-top"), UISide.Top))),
            ("Bottom", frame => frame.AddChild(Bind(new CollapsiblePanelComponent("demo-panel-bottom"), UISide.Bottom)))
        );

    private static CollapsiblePanelComponent Bind(CollapsiblePanelComponent panel, UISide side)
        => panel
            .SetSide(side)
            .BindStandard()
            .BindExpanded<CollapsiblePanelController>(static x => x.PanelGroup.Expanded)
            .BindPadding<CollapsiblePanelController>(static x => x.PanelGroup.Padding)
            .BindBackground<CollapsiblePanelController>(static x => x.PanelGroup.Background)
            .BindBorder(BorderGroup)
            // Set rather than bound: it is what the panel holds rather than something about the panel.
            .SetContent(new ParagraphComponent()
                .SetTitle("Filters")
                .SetDescription("What the panel holds goes away with it: press the switch and only the switch is left, on the edge the panel sits on.")
                .SetDescriptionType(UITextAppearance.Body)
                .SetWrapMode(UITextWrapMode.Wrap)
            )
            .SetPlacement(1, 1, 24, 1);

    protected override ContainerComponent CreateOptions()
        => DemoUI.CreateOptions(
            DemoUI.CreateOptionSection(MainGroup, "Standard"),
            DemoUI.CreateOptionSection(PanelGroup, "Panel"),
            DemoUI.CreateOptionSection(BorderGroup, "Border")
        );

    protected override IVisualComponent[] CreateExamples()
        => [CreateWorkspaceGroup(), CreateBandGroup(), CreateDetailsGroup()];

    protected override IReadOnlyList<DemoComponentTab> CreateExtraTabs()
        => [new DemoComponentTab("styles", "demo.tab.styles", [CreateSideAndDarkMatrixGroup()])];

    /// <summary>
    /// A workspace with three panes, each folding toward the edge it sits on; one clean outer frame with hairline inner dividers.
    /// </summary>
    private static ContainerComponent CreateWorkspaceGroup()
    {
        return DemoUI.CreateExample("Three panes around a workspace",
            new ContainerComponent()
                .SetColumn(1, UIGridUnit.Auto())
                .SetColumn(24, UIGridUnit.Auto())
                .AddRow(UIGridUnit.Auto())
                .SetBorderThickness(UIThickness.Uniform(1))
                .SetBorderColor(UIThemeColor.Border)
                .SetBorderRadius(UICornerRadius.Uniform(8))
                .SetOverflow(UIOverflow.Hidden)
                .AddChild(LogFolds(new CollapsiblePanelComponent("demo-workspace-filters"), "Filters")
                    .SetSide(UISide.Left)
                    .SetBackground(UIThemeColor.FromStyle(UIColorStyle.Surface))
                    .SetBorderThickness(UIThickness.All(0, 0, 1, 0))
                    .SetBorderColor(UIThemeColor.Border)
                    .SetPadding(UIThickness.Uniform(14))
                    .SetWidth(UIResponsive<UILayoutLength>.Create(UILayoutLength.Fill(), md: UILayoutLength.Absolute(220)))
                    .SetToggleContent(UIText.Label("Filters"))
                    .SetContent(UILayout.Stack(8)
                        .AddChild(new SwitchComponent().SetTitle("Only failures").SetValue(true))
                        .AddChild(new SwitchComponent().SetTitle("Include retries"))
                        .AddChild(new SwitchComponent().SetTitle("Last 24 hours").SetValue(true))
                    )
                    .SetPlacement(1, 1, 24, 1, md: UIGridPlacement.At(1, 1, 1, 1))
                )
                .AddChild(new SurfaceComponent()
                    .SetSurface(UISurfaceStyle.Background)
                    .SetVerticalAlignment(UIAlignment.Stretch)
                    .SetBorderThickness(UIThickness.Uniform(0))
                    .SetBorderRadius(UICornerRadius.Uniform(0))
                    .SetPadding(UIThickness.Uniform(16))
                    .SetContent(UILayout.Stack(10,
                        new TextComponent()
                            .SetTitle("Deploy #4821")
                            .SetTitleType(UITextAppearance.Subtitle)
                            .SetBadgeTitle("Running")
                            .SetBadgeVariant(UIBadgeVariant.Success),
                        new ParagraphComponent()
                            .SetDescription("The center workspace automatically reclaims space as the left filters, right detail inspector or bottom log fold away.")
                            .SetDescriptionType(UITextAppearance.Body)
                            .SetDescriptionColor(UIThemeColor.Muted)
                            .SetWrapMode(UITextWrapMode.Wrap)
                    ))
                    .SetPlacement(1, 2, 24, 1, md: UIGridPlacement.At(2, 1, 22, 1))
                )
                .AddChild(LogFolds(new CollapsiblePanelComponent("demo-workspace-detail"), "Detail")
                    .SetSide(UISide.Right)
                    .SetBackground(UIThemeColor.FromStyle(UIColorStyle.Surface))
                    .SetBorderThickness(UIThickness.All(1, 0, 0, 0))
                    .SetBorderColor(UIThemeColor.Border)
                    .SetPadding(UIThickness.Uniform(14))
                    .SetWidth(UIResponsive<UILayoutLength>.Create(UILayoutLength.Fill(), md: UILayoutLength.Absolute(240)))
                    .SetToggleContent(UIText.Label("Detail"))
                    .SetContent(UIDetails.List(("Started by", "Release bot"), ("Region", "eu-west"), ("Duration", "4 min 12 s")))
                    .SetPlacement(1, 3, 24, 1, md: UIGridPlacement.At(24, 1, 1, 1))
                )
                .AddChild(LogFolds(new CollapsiblePanelComponent("demo-workspace-log"), "Log")
                    .SetSide(UISide.Bottom)
                    .SetBackground(UIThemeColor.FromStyle(UIColorStyle.Surface))
                    .SetBorderThickness(UIThickness.All(0, 1, 0, 0))
                    .SetBorderColor(UIThemeColor.Border)
                    .SetPadding(UIThickness.Uniform(14))
                    .SetToggleContent(UIText.Label("Deployment log"))
                    .SetContent(UILayout.Stack(4)
                        .AddChild(new TextComponent().SetTitle("12:04:10  pulled image billing:4821").SetTitleType(UITextAppearance.Caption))
                        .AddChild(new TextComponent().SetTitle("12:04:31  migrations applied (3)").SetTitleType(UITextAppearance.Caption))
                        .AddChild(new TextComponent().SetTitle("12:08:22  health check passed").SetTitleType(UITextAppearance.Caption))
                    )
                    .SetPlacement(1, 4, 24, 1, md: UIGridPlacement.At(1, 2, 24, 1))
                ),
            columns: 24,
            note: "Each panel sits in an `Auto` track and fires `OnExpand`/`OnCollapse` on user toggle; center content expands cleanly into freed tracks.",
            context: WorkspaceGroup
        );
    }

    private static CollapsiblePanelComponent LogFolds(CollapsiblePanelComponent panel, string pane)
        => panel
            .OnExpandLiteral(nameof(CollapsiblePanelController.PaneExpanded), new KeyValuePair<string, object?>("pane", pane))
            .OnCollapseLiteral(nameof(CollapsiblePanelController.PaneCollapsed), new KeyValuePair<string, object?>("pane", pane));

    /// <summary>
    /// A band across the top that folds upward, framed together with the content beneath it.
    /// </summary>
    private static ContainerComponent CreateBandGroup()
    {
        return DemoUI.CreateExample("Top collapsible banner",
            new ContainerComponent()
                .AddRow(UIGridUnit.Auto())
                .SetRow(1, UIGridUnit.Auto())
                .SetRow(2, UIGridUnit.Star())
                .SetBorderThickness(UIThickness.Uniform(1))
                .SetBorderColor(UIThemeColor.Border)
                .SetBorderRadius(UICornerRadius.Uniform(8))
                .SetOverflow(UIOverflow.Hidden)
                .AddChild(new CollapsiblePanelComponent("demo-band")
                    .SetSide(UISide.Top)
                    .SetBackground(UIThemeColor.FromStyle(UIColorStyle.Surface))
                    .SetBorderThickness(UIThickness.All(0, 0, 0, 1))
                    .SetBorderColor(UIThemeColor.Border)
                    .SetPadding(UIThickness.All(16, 12, 16, 12))
                    .SetToggleContent(UIText.Label("Maintenance notice"))
                    .SetContent(new TextComponent()
                        .SetIcon(DemoIcons.Outline(DemoIcons.Alert))
                        .SetIconColor(UIThemeColor.FromStyle(UIColorStyle.Warning))
                        .SetTitle("Maintenance window")
                        .SetTitleType(UITextAppearance.Subtitle)
                        .SetDescription("Saturday 02:00–04:00 UTC — production deploys are paused during database migration.")
                        .SetDescriptionType(UITextAppearance.Caption)
                        .SetDescriptionColor(UIThemeColor.Muted)
                        .SetWrapMode(UITextWrapMode.Wrap)
                    )
                    .SetPlacement(1, 1, 24, 1)
                )
                .AddChild(new SurfaceComponent()
                    .SetSurface(UISurfaceStyle.Background)
                    .SetBorderThickness(UIThickness.Uniform(0))
                    .SetBorderRadius(UICornerRadius.Uniform(0))
                    .SetPadding(UIThickness.Uniform(16))
                    .SetContent(UILayout.Stack(8,
                        UIText.Subtitle("Deploys", "Main workspace beneath the collapsible top band."),
                        UIDetails.List(("billing · #482", "Healthy · eu-west"), ("panel · #902", "Queued for 04:00 UTC"))
                    ))
                    .SetPlacement(1, 2, 24, 1)
                ),
            columns: 24,
            note: "`SetSide(UISide.Top)` folds the top band into its toggle bar while the content below moves up smoothly."
        );
    }

    /// <summary>
    /// <c>ShowCollapseToggle</c> off: the panel draws no switch, and a button in the work's own head opens and folds it through the
    /// bound <c>Expanded</c>.
    /// </summary>
    private static ContainerComponent CreateDetailsGroup()
    {
        return DemoUI.CreateExample("External trigger (ShowCollapseToggle = false)",
            new ContainerComponent()
                .SetColumn(24, UIGridUnit.Auto())
                .SetBorderThickness(UIThickness.Uniform(1))
                .SetBorderColor(UIThemeColor.Border)
                .SetBorderRadius(UICornerRadius.Uniform(8))
                .SetOverflow(UIOverflow.Hidden)
                .AddChild(new SurfaceComponent()
                    .SetSurface(UISurfaceStyle.Background)
                    .SetVerticalAlignment(UIAlignment.Stretch)
                    .SetBorderThickness(UIThickness.Uniform(0))
                    .SetBorderRadius(UICornerRadius.Uniform(0))
                    .SetPadding(UIThickness.Uniform(16))
                    .SetContent(UILayout.Stack(12)
                        .AddChild(UILayout.Ends(
                                UIText.Subtitle("db-us-east-2", "Dedicated · us-east · Maintenance"),
                                new ButtonComponent()
                                    .OnClick(nameof(CollapsiblePanelController.ToggleDetails))
                                    .SetVariant(UIButtonVariant.Outline)
                                    .SetSize(UISize.Small)
                                    .SetIcon(DemoIcons.Outline(DemoIcons.FileText))
                                    .SetTitle("Details")
                            )
                        )
                        .AddChild(new ParagraphComponent()
                            .SetDescription("The database is being resized to Dedicated under change request CHG-482. Writes are held for the window; reads are served from the replica in eu-central.")
                            .SetDescriptionType(UITextAppearance.Body)
                            .SetDescriptionColor(UIThemeColor.Muted)
                            .SetWrapMode(UITextWrapMode.Wrap)
                        )
                    )
                    .SetPlacement(1, 1, 24, 1, md: UIGridPlacement.At(1, 1, 23, 1))
                )
                .AddChild(new CollapsiblePanelComponent()
                    .SetSide(UISide.Right)
                    .SetShowCollapseToggle(false)
                    .BindExpanded<PanelDetailsGroupContext>(static x => x.Expanded, UIBindingScope.Relative)
                    .SetBackground(UIThemeColor.FromStyle(UIColorStyle.Surface))
                    .SetBorderThickness(UIResponsive<UIThickness>.Create(UIThickness.All(0, 1, 0, 0), md: UIThickness.All(1, 0, 0, 0)))
                    .SetBorderColor(UIThemeColor.Border)
                    .SetPadding(UIThickness.Uniform(16))
                    .SetWidth(UIResponsive<UILayoutLength>.Create(UILayoutLength.Fill(), md: UILayoutLength.Absolute(260)))
                    .SetContent(UIDetails.List(("Plan", "Dedicated"), ("Window", "Sat 02:00–04:00 UTC"), ("Approved by", "Grace Kim")))
                    .SetPlacement(1, 2, 24, 1, md: UIGridPlacement.At(24, 1, 1, 1))
                ),
            columns: 24,
            note: "`SetShowCollapseToggle(false)` hides the built-in toggle so an external button drives `Expanded` via controller binding.",
            context: DetailsGroup
        );
    }

    private static ContainerComponent CreateSideAndDarkMatrixGroup()
        => DemoUI.CreateExample("Tinted top banner & Dark-theme collapsible inspector",
            UILayout.Columns(16,
                new ContainerComponent()
                    .SetRow(1, UIGridUnit.Auto())
                    .AddRow(UIGridUnit.Auto())
                    .SetBorderThickness(UIThickness.Uniform(1))
                    .SetBorderColor(UIThemeColor.Border)
                    .SetBorderRadius(UICornerRadius.Uniform(8))
                    .SetOverflow(UIOverflow.Hidden)
                    .AddChild(new CollapsiblePanelComponent("demo-panel-matrix-top")
                        .SetSide(UISide.Top)
                        .SetBackground(UIThemeColor.FromStyle(UIColorStyle.Info))
                        .SetPadding(UIThickness.Uniform(12))
                        .SetToggleContent(UIText.Label("Scheduled maintenance"))
                        .SetContent(UIText.Caption("eu-north disk migration", "Saturday 02:00–04:00 UTC"))
                        .SetPlacement(1, 1, 24, 1)
                    )
                    .AddChild(new SurfaceComponent()
                        .SetSurface(UISurfaceStyle.Background)
                        .SetBorderThickness(UIThickness.Uniform(0))
                        .SetBorderRadius(UICornerRadius.Uniform(0))
                        .SetPadding(UIThickness.Uniform(14))
                        .SetContent(UIText.Body("Cluster overview", "Fold the top banner to reclaim vertical room."))
                        .SetPlacement(1, 2, 24, 1)
                    ),
                DemoUI.CreateDarkIsland(new ContainerComponent()
                    .SetColumn(1, UIGridUnit.Auto())
                    .AddChild(new CollapsiblePanelComponent("demo-panel-matrix-dark")
                        .SetSide(UISide.Left)
                        .SetBackground(UIThemeColor.FromStyle(UIColorStyle.Surface))
                        .SetPadding(UIThickness.Uniform(12))
                        .SetWidth(UILayoutLength.Absolute(180))
                        .SetToggleContent(UIText.Label("Nodes"))
                        .SetContent(UILayout.Stack(6,
                            UIText.Caption("api-eu-west-1", "Healthy"),
                            UIText.Caption("api-eu-west-2", "Healthy")
                        ))
                        .SetPlacement(1, 1, 1, 1)
                    )
                    .AddChild(new SurfaceComponent()
                        .SetSurface(UISurfaceStyle.Background)
                        .SetBorderThickness(UIThickness.Uniform(0))
                        .SetBorderRadius(UICornerRadius.Uniform(0))
                        .SetPadding(UIThickness.Uniform(14))
                        .SetContent(UIText.Body("Dark workspace", "Fold the left rail on a dark island."))
                        .SetPlacement(2, 1, 23, 1)
                    ),
                    padding: 0
                ).SetOverflow(UIOverflow.Hidden)
            ),
            columns: 24
        );
}
