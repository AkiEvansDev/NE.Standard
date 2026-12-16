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
    /// A workspace with three panes, each folding toward the edge it sits on; the side panes wear their titles beside their switches,
    /// and each pane's switch tells the controller which way it went.
    /// </summary>
    private static ContainerComponent CreateWorkspaceGroup()
    {
        return DemoUI.CreateExample("Three panes around a workspace",
            new ContainerComponent()
                .SetColumn(1, UIGridUnit.Auto())
                .SetColumn(24, UIGridUnit.Auto())
                .AddRow(UIGridUnit.Auto())
                .SetOverflow(UIOverflow.Hidden)
                .AddChild(LogFolds(new CollapsiblePanelComponent("demo-workspace-filters"), "Filters")
                    .SetSide(UISide.Left)
                    .SetBackground(UIThemeColor.FromStyle(UIColorStyle.Surface))
                    .SetPadding(UIThickness.Uniform(12))
                    // The whole line while the panes stand one under another, a side's width once they stand beside the work.
                    .SetWidth(UIResponsive<UILayoutLength>.Create(UILayoutLength.Fill(), md: UILayoutLength.Absolute(220)))
                    // The pane's title beside its switch, gone with the content when the pane folds.
                    .SetToggleContent(UIText.Label("Filters"))
                    .SetContent(UILayout.Stack(8)
                        .AddChild(new SwitchComponent().SetTitle("Only failures").SetValue(true))
                        .AddChild(new SwitchComponent().SetTitle("Include retries"))
                        .AddChild(new SwitchComponent().SetTitle("Last 24 hours").SetValue(true))
                    )
                    .SetPlacement(1, 1, 24, 1, md: UIGridPlacement.At(1, 1, 1, 1))
                )
                .AddChild(new SurfaceComponent()
                    .SetSurface(UISurfaceStyle.Surface)
                    .SetContent(new ParagraphComponent()
                        .SetTitle("Deploy #4821")
                        .SetDescription("The work sits between the panes and takes whatever room they give back. Fold the filters and it grows to the left; fold the detail and it grows to the right; fold the log and it grows down.")
                        .SetDescriptionType(UITextAppearance.Body)
                        .SetWrapMode(UITextWrapMode.Wrap)
                    )
                    .SetPlacement(1, 2, 24, 1, md: UIGridPlacement.At(2, 1, 22, 1))
                )
                .AddChild(LogFolds(new CollapsiblePanelComponent("demo-workspace-detail"), "Detail")
                    .SetSide(UISide.Right)
                    .SetBackground(UIThemeColor.FromStyle(UIColorStyle.Surface))
                    .SetPadding(UIThickness.Uniform(12))
                    .SetWidth(UIResponsive<UILayoutLength>.Create(UILayoutLength.Fill(), md: UILayoutLength.Absolute(240)))
                    // The pane's title beside its switch, gone with the content when the pane folds.
                    .SetToggleContent(UIText.Label("Detail"))
                    // A detail pane is read, not operated: the key-value list, as a summary anywhere else would be.
                    .SetContent(UIDetails.List(("Started by", "Release bot"), ("Region", "eu-west"), ("Duration", "4 min 12 s")))
                    .SetPlacement(1, 3, 24, 1, md: UIGridPlacement.At(24, 1, 1, 1))
                )
                .AddChild(LogFolds(new CollapsiblePanelComponent("demo-workspace-log"), "Log")
                    .SetSide(UISide.Bottom)
                    .SetBackground(UIThemeColor.FromStyle(UIColorStyle.Surface))
                    .SetPadding(UIThickness.Uniform(12))
                    .SetContent(UILayout.Stack(4)
                        .AddChild(UIText.Label("Log"))
                        .AddChild(new TextComponent().SetTitle("12:04:10  pulled image billing:4821").SetTitleType(UITextAppearance.Caption))
                        .AddChild(new TextComponent().SetTitle("12:04:31  migrations applied (3)").SetTitleType(UITextAppearance.Caption))
                        .AddChild(new TextComponent().SetTitle("12:08:22  health check passed").SetTitleType(UITextAppearance.Caption))
                    )
                    .SetPlacement(1, 4, 24, 1, md: UIGridPlacement.At(1, 2, 24, 1))
                ),
            columns: 24,
            note: "Each pane's switch raises Expand or Collapse, one command per press, the pane named by a literal argument; the line below is the last one. Only a press raises them: a bound Expanded the controller pushes raises neither.",
            context: WorkspaceGroup
        );
    }

    private static CollapsiblePanelComponent LogFolds(CollapsiblePanelComponent panel, string pane)
        => panel
            .OnExpandLiteral(nameof(CollapsiblePanelController.PaneExpanded), new KeyValuePair<string, object?>("pane", pane))
            .OnCollapseLiteral(nameof(CollapsiblePanelController.PaneCollapsed), new KeyValuePair<string, object?>("pane", pane));

    /// <summary>
    /// A band across the top that folds upward, with its switch under the band at its start.
    /// </summary>
    private static ContainerComponent CreateBandGroup()
    {
        return DemoUI.CreateExample("A band across the top",
            new ContainerComponent()
                .AddRow(UIGridUnit.Auto())
                .SetRow(1, UIGridUnit.Auto())
                .SetRow(2, UIGridUnit.Star())
                .AddChild(new CollapsiblePanelComponent("demo-band")
                    .SetSide(UISide.Top)
                    .SetBackground(UIThemeColor.FromStyle(UIColorStyle.Surface))
                    .SetPadding(UIThickness.Uniform(12))
                    .SetContent(new StackPanelComponent()
                        .SetOrientation(UIOrientation.Horizontal)
                        .SetSpacing(16)
                        .SetVerticalAlignment(UIAlignment.Center)
                        .AddChild(new TextComponent().SetIcon(DemoIcons.Outline(DemoIcons.Alert)).SetTitle("Maintenance window").SetDescription("Saturday 02:00–04:00 UTC — deploys are held while it runs.").SetWrapMode(UITextWrapMode.Wrap))
                    )
                    .SetPlacement(1, 1, 24, 1)
                )
                .AddChild(new ParagraphComponent()
                    .SetTitle("Deploys")
                    .SetDescription("What stays on screen when the band above it is folded away.")
                    .SetDescriptionType(UITextAppearance.Body)
                    .SetWrapMode(UITextWrapMode.Wrap)
                    .SetMargin(UIThickness.All(0, 16, 0, 0))
                    .SetPlacement(1, 2, 24, 1)
                ),
            columns: 24
        );
    }

    /// <summary>
    /// <c>ShowCollapseToggle</c> off: the panel draws no switch, and a button in the work's own head opens and folds it through the
    /// bound <c>Expanded</c>.
    /// </summary>
    private static ContainerComponent CreateDetailsGroup()
    {
        return DemoUI.CreateExample("Opened from the page's own button",
            new ContainerComponent()
                .SetColumn(24, UIGridUnit.Auto())
                .SetOverflow(UIOverflow.Hidden)
                .AddChild(new SurfaceComponent()
                    .SetSurface(UISurfaceStyle.Surface)
                    .SetVerticalAlignment(UIAlignment.Stretch)
                    .SetContent(UILayout.Stack(12)
                        .AddChild(UILayout.Ends(
                                UIText.Subtitle("db-us-east-2", "Dedicated · us-east · Maintenance"),
                                new ButtonComponent()
                                    .OnClick(nameof(CollapsiblePanelController.ToggleDetails))
                                    .SetVariant(UIButtonVariant.Ghost)
                                    .SetSize(UISize.Small)
                                    .SetIcon(DemoIcons.Outline(DemoIcons.FileText))
                                    .SetTitle("Details")
                            )
                        )
                        .AddChild(new ParagraphComponent()
                            .SetDescription("The database is being resized to Dedicated under change request CHG-482. Writes are held for the window; reads are served from the replica in eu-central.")
                            .SetDescriptionType(UITextAppearance.Body)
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
                    .SetPadding(UIThickness.Uniform(12))
                    // Under the work on a phone, a side's width beside it from the medium width up.
                    .SetMargin(UIResponsive<UIThickness>.Create(UIThickness.All(0, 12, 0, 0), md: UIThickness.All(16, 0, 0, 0)))
                    .SetWidth(UIResponsive<UILayoutLength>.Create(UILayoutLength.Fill(), md: UILayoutLength.Absolute(240)))
                    .SetContent(UIDetails.List(("Plan", "Dedicated"), ("Window", "Sat 02:00–04:00 UTC"), ("Approved by", "Grace Kim")))
                    .SetPlacement(1, 2, 24, 1, md: UIGridPlacement.At(24, 1, 1, 1))
                ),
            columns: 24,
            note: "SetShowCollapseToggle(false): the panel draws no switch of its own, so nothing on its edge says it is there. The Details button in the work's head writes Expanded on the controller, and the panel opens or folds to it; the work takes back the room it leaves.",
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
                        .SetPadding(UIThickness.Uniform(12))
                        .SetContent(UIText.Body("Cluster overview", "Fold the top banner to reclaim vertical room."))
                        .SetPlacement(1, 2, 24, 1)
                    ),
                new SurfaceComponent()
                    .SetTheme(UIThemeMode.Dark)
                    .SetSurface(UISurfaceStyle.Background)
                    .SetPadding(UIThickness.Uniform(0))
                    .SetOverflow(UIOverflow.Hidden)
                    .SetContent(new ContainerComponent()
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
                            .SetPadding(UIThickness.Uniform(12))
                            .SetContent(UIText.Body("Dark workspace", "Fold the left rail on a dark island."))
                            .SetPlacement(2, 1, 23, 1)
                        )
                    )
            ),
            columns: 24
        );
}
