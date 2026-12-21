using System.Collections.Generic;
using DemoApp.Controllers.Base;
using DemoApp.Controllers.Layouts.PaneContainer;
using DemoApp.Views.Base;

namespace DemoApp.Views.Layouts.PaneContainer;

/// <summary>
/// A workspace of three panes — a chat, and a column of two tool panes beside it — whose layout and bars are bound, so what the viewer
/// arranges is the controller's; then a board of four panes the browser keeps, a column that keeps its width, a wall of places of two
/// sizes, and an overview whose order the controller keeps and puts back.
/// </summary>
internal sealed class PaneContainerView : DemoComponentView, IUIViewDefinition
{
    private const string MainGroup = nameof(DemoStandardController.MainGroup);
    private const string PaneGroup = nameof(PaneContainerController.PaneGroup);
    private const string OverviewGroup = nameof(PaneContainerController.OverviewGroup);

    public static string ViewKey => "demo.layouts.pane-container";

    protected override string ComponentRoute => "/layouts/pane-container";
    protected override string Header => "demo.layouts.pane-container.header";
    protected override string HeaderDescription => "demo.layouts.pane-container.description";

    // Panes stand side by side or not at all: on a phone the preview keeps its width and scrolls sideways.
    protected override ContainerComponent CreatePreview()
        => DemoUI.CreatePreview(frame => frame.AddChild(new ScrollContainerComponent()
            .HorizontalScrollOnly()
            .AddChild(CreateWorkspace())
            .SetPlacement(1, 1, 24, 1)
        ), 380, framed: false);

    /// <summary>
    /// The chat across three rows on the left; on the right the tasks over the tree, a bar between the two columns and one between the
    /// two tool panes. A pane carried onto another's place trades places with it; the bars size the places, whichever pane stands there.
    /// </summary>
    private static PaneContainerComponent CreateWorkspace()
        => new PaneContainerComponent()
            .SetWidth(UILayoutLength.Fill())
            .SetMinWidth(UILayoutLength.Absolute(560))
            .SetHeight(UILayoutLength.Absolute(360))
            .SetColumn(16, UIGridUnit.Auto())
            .SetRow(1, UIGridUnit.Star())
            .AddRow(UIGridUnit.Auto())
            .AddRow(UIGridUnit.Star())
            .SetBorderThickness(UIThickness.Uniform(1))
            .SetBorderColor(UIThemeColor.Border)
            .SetBorderRadius(UICornerRadius.Uniform(8))
            .SetOverflow(UIOverflow.Hidden)
            .AddPane("chat", UIGridPlacement.At(1, 1, 15, 3), WorkspacePane(UISurfaceStyle.Background, UILayout.Stack(12,
                UIText.Subtitle("Release chat", "Drag any top grip onto another pane to swap places."),
                new SurfaceComponent()
                    .SetSurface(UISurfaceStyle.Surface)
                    .SetBorderThickness(UIThickness.Uniform(0))
                    .SetPadding(UIThickness.All(12, 8, 12, 8))
                    .SetContent(UIText.Caption("Robin Hale · 12:04", "Canary in eu-west passed all 12 probes.")),
                new SurfaceComponent()
                    .SetSurface(UISurfaceStyle.Tinted)
                    .SetBackground(UIThemeColor.Primary)
                    .SetBorderThickness(UIThickness.Uniform(0))
                    .SetPadding(UIThickness.All(12, 8, 12, 8))
                    .SetContent(UIText.Caption("Grace Kim · 12:05", "Promoting wave 2 to eu-central now."))
            )))
            .AddPane("tasks", UIGridPlacement.At(17, 1, 8, 1), WorkspacePane(UISurfaceStyle.Surface, UILayout.Stack(8,
                UIText.Label("Tasks"),
                new TextComponent().SetIcon(DemoIcons.Outline(DemoIcons.Check)).SetIconColor(UIThemeColor.FromStyle(UIColorStyle.Success)).SetTitle("Build billing:2.5.0").SetTitleType(UITextAppearance.Caption),
                new TextComponent().SetIcon(DemoIcons.Outline(DemoIcons.Clock)).SetIconColor(UIThemeColor.FromStyle(UIColorStyle.Warning)).SetTitle("Drain eu-central-1").SetTitleType(UITextAppearance.Caption)
            )))
            .AddPane("tree", UIGridPlacement.At(17, 3, 8, 1), WorkspacePane(UISurfaceStyle.Surface, UILayout.Stack(8,
                UIText.Label("Working tree"),
                new TextComponent().SetIcon(DemoIcons.Outline(DemoIcons.FileText)).SetTitle("deploy.yaml").SetTitleType(UITextAppearance.Caption),
                new TextComponent().SetIcon(DemoIcons.Outline(DemoIcons.FileText)).SetTitle("health-check.cs").SetTitleType(UITextAppearance.Caption)
            )))
            .AddChild(new GridSplitterComponent()
                .BindPosition<PaneContainerController>(static x => x.PaneGroup.SidePosition)
                .SetPlacement(16, 1, 1, 3)
            )
            .AddChild(new GridSplitterComponent()
                .SetOrientation(UIOrientation.Horizontal)
                .BindPosition<PaneContainerController>(static x => x.PaneGroup.ToolsPosition)
                .SetPlacement(17, 2, 8, 1)
            )
            .BindLayout<PaneContainerController>(static x => x.PaneGroup.Layout)
            .BindVisibility<DemoStandardController>(static x => x.MainGroup.Visibility)
            .BindEnabled<DemoStandardController>(static x => x.MainGroup.Enabled)
            .BindMargin<DemoStandardController>(static x => x.MainGroup.Margin)
            .BindTheme<DemoStandardController>(static x => x.MainGroup.Theme)
            .BindLoading<DemoStandardController>(static x => x.MainGroup.Loading)
            .SetPlacement(1, 1, 24, 1);

    /// <summary>
    /// A pane's opaque ground inside a split workspace so a lifted pane slides cleanly over its neighbours without double borders.
    /// </summary>
    private static SurfaceComponent WorkspacePane(UISurfaceStyle surface, IVisualComponent content)
        => new SurfaceComponent()
            .SetSurface(surface)
            .SetBackground(UIThemeColor.FromStyle(surface == UISurfaceStyle.Surface ? UIColorStyle.Surface : UIColorStyle.Background))
            .SetVerticalAlignment(UIAlignment.Stretch)
            .SetBorderThickness(UIThickness.Uniform(0))
            .SetBorderRadius(UICornerRadius.Uniform(0))
            .SetPadding(UIThickness.All(14, 18, 14, 14))
            .SetContent(content);

    protected override ContainerComponent CreateOptions()
        => DemoUI.CreateOptions(
            DemoUI.CreateOptionSection(MainGroup, "Standard"),
            DemoUI.CreateOptionSection(PaneGroup, "Panes", note: "Two-way bound: drag a pane or splitter and its row updates here.")
        );

    // The board across the page; the wall beside the overview, both read at half of it.
    protected override IVisualComponent[] CreateExamples()
        => [CreateBoardGroup(), CreateKeptGroup(), .. DemoUI.CreateColumns([CreateWallGroup()], [CreateOverviewGroup()])];

    protected override IReadOnlyList<DemoComponentTab> CreateExtraTabs()
        => [new DemoComponentTab("styles", "demo.tab.styles", [CreateDarkCommandCenterGroup()])];

    /// <summary>
    /// Four operational dashboard panes in a 2×2 grid: drag any top grip to rearrange, persisted locally by the browser.
    /// </summary>
    private static ContainerComponent CreateBoardGroup()
    {
        return DemoUI.CreateExample("Browser-persisted grid",
            new ScrollContainerComponent()
                .HorizontalScrollOnly()
                .AddChild(new PaneContainerComponent("demo-panes-board")
                    .SetWidth(UILayoutLength.Fill())
                    .SetMinWidth(UILayoutLength.Absolute(480))
                    .SetRow(1, UIGridUnit.Star())
                    .AddRow(UIGridUnit.Star())
                    .SetSpacing(12)
                    .SetHeight(UILayoutLength.Absolute(260))
                    .AddPane("deploys", UIGridPlacement.At(1, 1, 12, 1), BoardTile(
                        DemoIcons.Upload, UIColorStyle.Primary, "Deploys", "3 running", UIBadgeVariant.Success,
                        "billing #482 · 12/12 healthy in eu-west"
                    ))
                    .AddPane("alerts", UIGridPlacement.At(13, 1, 12, 1), BoardTile(
                        DemoIcons.Alert, UIColorStyle.Warning, "Alerts", "1 open", UIBadgeVariant.Warning,
                        "db-us-east-2 disk at 78% · snapshot queued"
                    ))
                    .AddPane("costs", UIGridPlacement.At(1, 2, 12, 1), BoardTile(
                        DemoIcons.Clock, UIColorStyle.Info, "Monthly spend", "€1 420", UIBadgeVariant.Surface,
                        "Under €1 800 forecast · 14 days remaining"
                    ))
                    .AddPane("on-call", UIGridPlacement.At(13, 2, 12, 1), BoardTile(
                        DemoIcons.User, UIColorStyle.Default, "On call", "Platform", UIBadgeVariant.Surface,
                        "Robin Hale · eu-west shift until 18:00 UTC"
                    ))
                ),
            columns: 24,
            note: "Named and unbound: hover the top edge of any tile to reveal its grip and drag to swap; order is saved per browser."
        );
    }

    private static SurfaceComponent BoardTile(string icon, UIColorStyle iconTone, string title, string badge, UIBadgeVariant badgeVariant, string summary)
        => new SurfaceComponent()
            .SetSurface(UISurfaceStyle.Surface)
            .SetVerticalAlignment(UIAlignment.Stretch)
            .SetPadding(UIThickness.All(16, 18, 16, 14))
            .SetContent(UILayout.Stack(8,
                new TextComponent()
                    .SetIcon(DemoIcons.Outline(icon))
                    .SetIconColor(UIThemeColor.FromStyle(iconTone))
                    .SetTitle(title)
                    .SetTitleType(UITextAppearance.Subtitle)
                    .SetBadgeTitle(badge)
                    .SetBadgeVariant(badgeVariant),
                new ParagraphComponent()
                    .SetDescription(summary)
                    .SetDescriptionType(UITextAppearance.Caption)
                    .SetDescriptionColor(UIThemeColor.Muted)
            ));

    /// <summary>
    /// A document and a 240 px outline beside it that keeps its size when swapped to the opposite edge.
    /// </summary>
    private static ContainerComponent CreateKeptGroup()
    {
        return DemoUI.CreateExample("Fixed-width pane (keepsSize)",
            new ScrollContainerComponent()
                .HorizontalScrollOnly()
                .AddChild(new PaneContainerComponent("demo-panes-kept")
                    .SetWidth(UILayoutLength.Fill())
                    .SetMinWidth(UILayoutLength.Absolute(520))
                    .SetColumn(UIGridPlacement.GridColumns, UIGridUnit.Absolute(240))
                    .AddRow(UIGridUnit.Auto())
                    .SetSpacing(12)
                    .SetHeight(UILayoutLength.Absolute(220))
                    .AddPane("document", UIGridPlacement.At(1, 1, 23, 2), new SurfaceComponent()
                        .SetSurface(UISurfaceStyle.Background)
                        .SetVerticalAlignment(UIAlignment.Stretch)
                        .SetPadding(UIThickness.All(16, 18, 16, 16))
                        .SetContent(UILayout.Stack(8,
                            UIText.Subtitle("Release notes · 2.5.0", "eu-west, eu-central and us-east"),
                            new ParagraphComponent()
                                .SetDescription("Zero-downtime rolling cutover with a 10-minute canary health gate. Database index rebuilds now run off the deploy path.")
                                .SetDescriptionType(UITextAppearance.Body)
                                .SetDescriptionColor(UIThemeColor.Muted)
                        )), keepsSize: false
                    )
                    .AddPane("outline", UIGridPlacement.At(24, 1, 1, 2), new SurfaceComponent()
                        .SetSurface(UISurfaceStyle.Surface)
                        .SetVerticalAlignment(UIAlignment.Stretch)
                        .SetPadding(UIThickness.All(16, 18, 16, 16))
                        .SetContent(UILayout.Stack(6,
                            UIText.Label("Outline · 240 px"),
                            UIText.Caption("1 · Canary health gate"),
                            UIText.Caption("2 · Regional rollout order"),
                            UIText.Caption("3 · Rollback triggers"),
                            UIText.Caption("4 · Post-deploy metrics")
                        )), keepsSize: true
                    )
                ),
            columns: 24,
            note: "The outline pane sets `keepsSize: true`: swap it onto the left edge and it remains 240 px wide while the document takes the rest."
        );
    }

    /// <summary>
    /// Places of two sizes: a pane carried onto the large place takes its size, and the one standing there goes to the small place.
    /// </summary>
    private static ContainerComponent CreateWallGroup()
    {
        return DemoUI.CreateExample("Swapping across slot sizes",
            new ScrollContainerComponent()
                .HorizontalScrollOnly()
                .AddChild(new PaneContainerComponent("demo-panes-wall")
                    .SetWidth(UILayoutLength.Fill())
                    .SetMinWidth(UILayoutLength.Absolute(420))
                    .SetRow(1, UIGridUnit.Star())
                    .AddRow(UIGridUnit.Star())
                    .SetSpacing(10)
                    .SetHeight(UILayoutLength.Absolute(260))
                    .AddPane("cpu", UIGridPlacement.At(1, 1, 15, 2), new SurfaceComponent()
                        .SetSurface(UISurfaceStyle.Surface)
                        .SetVerticalAlignment(UIAlignment.Stretch)
                        .SetPadding(UIThickness.All(16, 18, 16, 16))
                        .SetContent(UILayout.Stack(10,
                            new TextComponent()
                                .SetTitle("42%")
                                .SetTitleType(UITextAppearance.Display)
                                .SetDescription("CPU · api-eu-west-1")
                                .SetDescriptionType(UITextAppearance.Caption)
                                .SetDescriptionColor(UIThemeColor.Muted),
                            new ProgressComponent().SetValue(42)
                        ))
                    )
                    .AddPane("memory", UIGridPlacement.At(16, 1, 9, 1), new SurfaceComponent()
                        .SetSurface(UISurfaceStyle.Surface)
                        .SetVerticalAlignment(UIAlignment.Stretch)
                        .SetPadding(UIThickness.All(14, 18, 14, 12))
                        .SetContent(new TextComponent()
                            .SetTitle("61%")
                            .SetTitleType(UITextAppearance.Title)
                            .SetBadgeTitle("9.8 GB")
                            .SetBadgeVariant(UIBadgeVariant.Surface)
                            .SetDescription("Memory · db-us-east-2")
                            .SetDescriptionType(UITextAppearance.Caption)
                            .SetDescriptionColor(UIThemeColor.Muted)
                        )
                    )
                    .AddPane("requests", UIGridPlacement.At(16, 2, 9, 1), new SurfaceComponent()
                        .SetSurface(UISurfaceStyle.Surface)
                        .SetVerticalAlignment(UIAlignment.Stretch)
                        .SetPadding(UIThickness.All(14, 18, 14, 12))
                        .SetContent(new TextComponent()
                            .SetTitle("18.4k")
                            .SetTitleType(UITextAppearance.Title)
                            .SetBadgeTitle("+6%")
                            .SetBadgeVariant(UIBadgeVariant.Success)
                            .SetDescription("Req / min · edge-router")
                            .SetDescriptionType(UITextAppearance.Caption)
                            .SetDescriptionColor(UIThemeColor.Muted)
                        )
                    )
                ),
            note: "Drag any compact metric pane onto the large slot to promote it; the displaced pane adopts the smaller slot automatically."
        );
    }

    /// <summary>
    /// A bound layout the viewer rearranges and the controller can put back: Restore writes the default, and the panes move to it.
    /// </summary>
    private static ContainerComponent CreateOverviewGroup()
    {
        return DemoUI.CreateExample("Two-way bound layout",
            UILayout.Stack(12)
                .AddChild(UIPage.Heading("Overview", "Drag a pane by its top grip to reorder.", new ButtonComponent()
                        .OnClick(nameof(PaneContainerController.RestoreOverview))
                        .SetVariant(UIButtonVariant.Outline)
                        .SetSize(UISize.Small)
                        .SetIcon(DemoIcons.Outline(DemoIcons.Undo))
                        .SetTitle("Restore")
                    )
                )
                .AddChild(new PaneContainerComponent()
                    .SetSpacing(10)
                    .SetHeight(UILayoutLength.Absolute(140))
                    .AddPane("alerts", UIGridPlacement.At(1, 1, 8, 1), OverviewTile("5", "Alerts", "open", UIColorStyle.Warning))
                    .AddPane("deploys", UIGridPlacement.At(9, 1, 8, 1), OverviewTile("3", "Deploys", "running", UIColorStyle.Success))
                    .AddPane("on-call", UIGridPlacement.At(17, 1, 8, 1), OverviewTile("Grace", "On call", "eu-west", UIColorStyle.Info))
                    .BindLayout<PaneOverviewGroupContext>(static x => x.Layout, UIBindingScope.Relative)
                )
                .AddChild(new TextComponent()
                    .SetTitle("Bound layout")
                    .SetTitleType(UITextAppearance.Caption)
                    .SetTitleColor(UIThemeColor.Muted)
                    .BindDescription<PaneOverviewGroupContext>(static x => x.Layout, UIBindingScope.Relative)
                    .SetDescriptionType(UITextAppearance.Caption)
                ),
            note: "`BindLayout` syncs every swap back to the controller; Restore writes the default layout string back to move panes.",
            context: OverviewGroup
        );
    }

    private static SurfaceComponent OverviewTile(string figure, string label, string sub, UIColorStyle tone)
        => new SurfaceComponent()
            .SetSurface(UISurfaceStyle.Surface)
            .SetVerticalAlignment(UIAlignment.Stretch)
            .SetPadding(UIThickness.All(14, 18, 14, 12))
            .SetContent(UILayout.Stack(4,
                UIText.Label(label),
                new TextComponent()
                    .SetTitle(figure)
                    .SetTitleType(UITextAppearance.Title)
                    .SetTitleColor(UIThemeColor.FromStyle(tone))
                    .SetDescription(sub)
                    .SetDescriptionType(UITextAppearance.Caption)
                    .SetDescriptionColor(UIThemeColor.Muted)
            ));

    private static ContainerComponent CreateDarkCommandCenterGroup()
        => DemoUI.CreateExample("Dark-theme command center board",
            DemoUI.CreateDarkIsland(new ScrollContainerComponent()
                .HorizontalScrollOnly()
                .AddChild(new PaneContainerComponent("demo-panes-dark-matrix")
                    .SetWidth(UILayoutLength.Fill())
                    .SetMinWidth(UILayoutLength.Absolute(480))
                    .SetRow(1, UIGridUnit.Star())
                    .AddRow(UIGridUnit.Star())
                    .SetSpacing(12)
                    .SetHeight(UILayoutLength.Absolute(260))
                    .AddPane("topology", UIGridPlacement.At(1, 1, 12, 2), new SurfaceComponent()
                        .SetSurface(UISurfaceStyle.Surface)
                        .SetVerticalAlignment(UIAlignment.Stretch)
                        .SetPadding(UIThickness.All(16, 18, 16, 16))
                        .SetContent(UILayout.Stack(10,
                            new TextComponent()
                                .SetIcon(DemoIcons.Outline(DemoIcons.Server))
                                .SetTitle("Cluster topology")
                                .SetTitleType(UITextAppearance.Subtitle)
                                .SetBadgeTitle("Healthy")
                                .SetBadgeVariant(UIBadgeVariant.Success),
                            UIDetails.List(("Primary", "eu-west · 12 pods"), ("Warm standby", "eu-central · 6 pods"), ("Edge ingress", "5 PoPs active"))
                        ))
                    )
                    .AddPane("latency", UIGridPlacement.At(13, 1, 12, 1), BoardTile(
                        DemoIcons.Bolt, UIColorStyle.Success, "p99 latency", "14.2 ms", UIBadgeVariant.Success,
                        "Nominal across all 5 regions · SLO 50 ms"
                    ))
                    .AddPane("events", UIGridPlacement.At(13, 2, 12, 1), BoardTile(
                        DemoIcons.Shield, UIColorStyle.Info, "Recent events", "TLS", UIBadgeVariant.Info,
                        "Wildcard certificate renewed · valid 90 days"
                    ))
                )
            ),
            columns: 24,
            note: "Dark-theme telemetry panes inside a borderless dark stage — zero nested frame double-borders."
        );
}
