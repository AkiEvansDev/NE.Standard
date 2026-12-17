using System.Collections.Generic;
using DemoApp.Controllers.Base;
using DemoApp.Controllers.Layouts.GridSplitter;
using DemoApp.Views.Base;

namespace DemoApp.Views.Layouts.GridSplitter;

/// <summary>
/// One splitter between two panes and every property that can be bound to it; then the three boundaries a desktop layout lets
/// the viewer move: a sidebar's edge, the lines between panes, and a log's top.
/// </summary>
/// <remarks>
/// Two panes in the preview because <c>Orientation</c> is not bindable, and their containers are unnamed with the position bound, so
/// a drag there is the page's controller's and goes with it. Every container in the examples is named, so the division chosen there
/// is there on the next visit — and painted before the first frame.
/// </remarks>
internal sealed class GridSplitterView : DemoComponentView, IUIViewDefinition
{
    private const string MainGroup = nameof(DemoStandardController.MainGroup);
    private const string SplitterGroup = nameof(GridSplitterController.SplitterGroup);

    public static string ViewKey => "demo.layouts.grid-splitter";

    protected override string ComponentRoute => "/layouts/grid-splitter";
    protected override string Header => "demo.layouts.grid-splitter.header";
    protected override string HeaderDescription => "demo.layouts.grid-splitter.description";

    protected override ContainerComponent CreatePreview()
        => DemoUI.CreatePreview(520, framed: false,
            ("Vertical: the columns either side", frame => frame.AddChild(CreateColumnsPane())),
            ("Horizontal: the rows either side", frame => frame.AddChild(CreateRowsPane()))
        );

    /// <summary>
    /// Two star runs with the bar in a content-sized column of its own: a drag re-weights the stars.
    /// </summary>
    private static ContainerComponent CreateColumnsPane()
        => new ContainerComponent()
            .SetColumn(12, UIGridUnit.Auto())
            .SetHeight(UILayoutLength.Absolute(180))
            .SetBorderThickness(UIThickness.Uniform(1))
            .SetBorderColor(UIThemeColor.Border)
            .SetBorderRadius(UICornerRadius.Uniform(8))
            .SetOverflow(UIOverflow.Hidden)
            .AddChild(Pane("Left", "Drag the bar or press Left/Right by Step. Double-click to reset.", UISurfaceStyle.Surface).SetPlacement(1, 1, 11, 1))
            .AddChild(Bind(new GridSplitterComponent(), UIOrientation.Vertical).SetPlacement(12, 1, 1, 1))
            .AddChild(Pane("Right", "Both sides use star tracks, keeping proportion across viewport resizes.", UISurfaceStyle.Background).SetPlacement(13, 1, 12, 1))
            .SetPlacement(1, 1, 24, 1);

    /// <summary>
    /// The same bar across the rows, in a container tall enough for a star row to mean something.
    /// </summary>
    private static ContainerComponent CreateRowsPane()
        => new ContainerComponent()
            .SetRow(1, UIGridUnit.Star())
            .AddRow(UIGridUnit.Auto())
            .AddRow(UIGridUnit.Star())
            .SetHeight(UILayoutLength.Absolute(200))
            .SetBorderThickness(UIThickness.Uniform(1))
            .SetBorderColor(UIThemeColor.Border)
            .SetBorderRadius(UICornerRadius.Uniform(8))
            .SetOverflow(UIOverflow.Hidden)
            .AddChild(Pane("Top", "Horizontal splitter resizing two star rows.", UISurfaceStyle.Background).SetPlacement(1, 1, 24, 1))
            .AddChild(Bind(new GridSplitterComponent(), UIOrientation.Horizontal).SetPlacement(1, 2, 24, 1))
            .AddChild(Pane("Bottom", "Up/Down move by Step; Home and End jump to either limit.", UISurfaceStyle.Surface).SetPlacement(1, 3, 24, 1))
            .SetPlacement(1, 1, 24, 1);

    private static GridSplitterComponent Bind(GridSplitterComponent splitter, UIOrientation orientation)
        => splitter
            .SetOrientation(orientation)
            .BindStandard()
            .BindStep<GridSplitterController>(static x => x.SplitterGroup.Step)
            .BindColor<GridSplitterController>(static x => x.SplitterGroup.Color)
            .BindPosition<GridSplitterController>(static x => x.SplitterGroup.Position);

    /// <summary>A borderless inner pane; the outer workspace draws one crisp border and the splitter divides it.</summary>
    private static SurfaceComponent Pane(string title, string description, UISurfaceStyle surface = UISurfaceStyle.Background)
        => new SurfaceComponent()
            .SetSurface(surface)
            .SetBackground(UIThemeColor.FromStyle(surface == UISurfaceStyle.Surface ? UIColorStyle.Surface : UIColorStyle.Background))
            .SetVerticalAlignment(UIAlignment.Stretch)
            .SetBorderThickness(UIThickness.Uniform(0))
            .SetBorderRadius(UICornerRadius.Uniform(0))
            .SetPadding(UIThickness.Uniform(14))
            .SetContent(new ParagraphComponent()
                .SetTitle(title)
                .SetDescription(description)
                .SetDescriptionType(UITextAppearance.Caption)
                .SetDescriptionColor(UIThemeColor.Muted)
                .SetWrapMode(UITextWrapMode.Wrap)
            );

    protected override ContainerComponent CreateOptions()
        => DemoUI.CreateOptions(
            DemoUI.CreateOptionSection(MainGroup, "Standard"),
            DemoUI.CreateOptionSection(SplitterGroup, "Splitter", note: "Step controls keyboard arrows; Position binds the leading share two-way.")
        );

    protected override IVisualComponent[] CreateExamples()
        => [CreateSidebarGroup(), CreatePanesGroup(), CreateLogGroup(), CreateResponsiveGroup()];

    protected override IReadOnlyList<DemoComponentTab> CreateExtraTabs()
        => [new DemoComponentTab("styles", "demo.tab.styles", [CreateColorAndDarkMatrixGroup()])];

    /// <summary>
    /// A fixed sidebar beside the work: the drag writes the sidebar's pixels, between the floor and the ceiling its track carries.
    /// </summary>
    private static ContainerComponent CreateSidebarGroup()
    {
        return DemoUI.CreateExample("Resizable sidebar with min/max bounds",
            new ScrollContainerComponent().HorizontalScrollOnly().AddChild(new ContainerComponent("demo-split-sidebar")
                .SetWidth(UILayoutLength.Fill())
                .SetMinWidth(UILayoutLength.Absolute(560))
                .SetColumn(1, UIGridUnit.Absolute(220, min: 160, max: 420))
                .SetColumn(2, UIGridUnit.Auto())
                .SetHeight(UILayoutLength.Absolute(240))
                .SetBorderThickness(UIThickness.Uniform(1))
                .SetBorderColor(UIThemeColor.Border)
                .SetBorderRadius(UICornerRadius.Uniform(8))
                .SetOverflow(UIOverflow.Hidden)
                .AddChild(new SurfaceComponent()
                    .SetSurface(UISurfaceStyle.Surface)
                    .SetBackground(UIThemeColor.FromStyle(UIColorStyle.Surface))
                    .SetVerticalAlignment(UIAlignment.Stretch)
                    .SetBorderThickness(UIThickness.Uniform(0))
                    .SetBorderRadius(UICornerRadius.Uniform(0))
                    .SetPadding(UIThickness.Uniform(16))
                    .SetContent(UILayout.Stack(10)
                        .AddChild(UIText.Label("Filters"))
                        .AddChild(new SwitchComponent().SetTitle("Only failures").SetValue(true))
                        .AddChild(new SwitchComponent().SetTitle("Include retries"))
                        .AddChild(new SwitchComponent().SetTitle("Last 24 hours").SetValue(true))
                    )
                    .SetPlacement(1, 1, 1, 1)
                )
                .AddChild(new GridSplitterComponent().SetPlacement(2, 1, 1, 1))
                .AddChild(new SurfaceComponent()
                    .SetSurface(UISurfaceStyle.Background)
                    .SetVerticalAlignment(UIAlignment.Stretch)
                    .SetBorderThickness(UIThickness.Uniform(0))
                    .SetBorderRadius(UICornerRadius.Uniform(0))
                    .SetPadding(UIThickness.Uniform(16))
                    .SetContent(UILayout.Stack(12,
                        new TextComponent()
                            .SetTitle("Deploy #4821")
                            .SetTitleType(UITextAppearance.Subtitle)
                            .SetDescription("Sidebar track is 220 px clamped between 160 px and 420 px; workspace takes remaining width.")
                            .SetDescriptionType(UITextAppearance.Caption)
                            .SetDescriptionColor(UIThemeColor.Muted)
                            .SetBadgeTitle("Healthy")
                            .SetBadgeVariant(UIBadgeVariant.Success),
                        UIDetails.List(("Region", "eu-west · Amsterdam"), ("Image", "billing:2.5.0"), ("Duration", "4 min 12 s"))
                    ))
                    .SetPlacement(3, 1, 22, 1)
                )
            ),
            columns: 24,
            note: "Named container persists the dragged width per browser before first paint; double-click the divider to reset to 220 px."
        );
    }

    /// <summary>
    /// Three star panes and two bars: each bar re-divides the two panes it stands between and leaves the third alone.
    /// </summary>
    private static ContainerComponent CreatePanesGroup()
    {
        return DemoUI.CreateExample("Three panes, two splitters",
            new ScrollContainerComponent().HorizontalScrollOnly().AddChild(new ContainerComponent("demo-split-panes")
                .SetWidth(UILayoutLength.Fill())
                .SetMinWidth(UILayoutLength.Absolute(560))
                .SetColumn(8, UIGridUnit.Auto())
                .SetColumn(17, UIGridUnit.Auto())
                .SetHeight(UILayoutLength.Absolute(220))
                .SetBorderThickness(UIThickness.Uniform(1))
                .SetBorderColor(UIThemeColor.Border)
                .SetBorderRadius(UICornerRadius.Uniform(8))
                .SetOverflow(UIOverflow.Hidden)
                .AddChild(new SurfaceComponent()
                    .SetSurface(UISurfaceStyle.Surface)
                    .SetBackground(UIThemeColor.FromStyle(UIColorStyle.Surface))
                    .SetVerticalAlignment(UIAlignment.Stretch)
                    .SetBorderThickness(UIThickness.Uniform(0))
                    .SetBorderRadius(UICornerRadius.Uniform(0))
                    .SetPadding(UIThickness.Uniform(14))
                    .SetContent(UILayout.Stack(8,
                        UIText.Label("Servers"),
                        new TextComponent().SetIcon(DemoIcons.Outline(DemoIcons.Server)).SetTitle("api-eu-west-1").SetTitleType(UITextAppearance.Caption).SetBadgeTitle("OK").SetBadgeVariant(UIBadgeVariant.Success),
                        new TextComponent().SetIcon(DemoIcons.Outline(DemoIcons.Server)).SetTitle("db-us-east-2").SetTitleType(UITextAppearance.Caption).SetBadgeTitle("78%").SetBadgeVariant(UIBadgeVariant.Warning),
                        new TextComponent().SetIcon(DemoIcons.Outline(DemoIcons.Server)).SetTitle("edge-eu-north-1").SetTitleType(UITextAppearance.Caption).SetBadgeTitle("OK").SetBadgeVariant(UIBadgeVariant.Success)
                    ))
                    .SetPlacement(1, 1, 7, 1)
                )
                .AddChild(new GridSplitterComponent().SetPlacement(8, 1, 1, 1))
                .AddChild(new SurfaceComponent()
                    .SetSurface(UISurfaceStyle.Background)
                    .SetVerticalAlignment(UIAlignment.Stretch)
                    .SetBorderThickness(UIThickness.Uniform(0))
                    .SetBorderRadius(UICornerRadius.Uniform(0))
                    .SetPadding(UIThickness.Uniform(14))
                    .SetContent(UILayout.Stack(10,
                        UIText.Label("Metrics"),
                        UILayout.Stack(4, UIText.Caption("CPU load · 42%"), new ProgressComponent().SetValue(42)),
                        UILayout.Stack(4, UIText.Caption("Memory · 61%"), new ProgressComponent().SetValue(61)),
                        UILayout.Stack(4, UIText.Caption("Disk · 78%"), new ProgressComponent().SetValue(78).SetColor(UIThemeColor.FromStyle(UIColorStyle.Warning)))
                    ))
                    .SetPlacement(9, 1, 8, 1)
                )
                .AddChild(new GridSplitterComponent().SetPlacement(17, 1, 1, 1))
                .AddChild(new SurfaceComponent()
                    .SetSurface(UISurfaceStyle.Surface)
                    .SetBackground(UIThemeColor.FromStyle(UIColorStyle.Surface))
                    .SetVerticalAlignment(UIAlignment.Stretch)
                    .SetBorderThickness(UIThickness.Uniform(0))
                    .SetBorderRadius(UICornerRadius.Uniform(0))
                    .SetPadding(UIThickness.Uniform(14))
                    .SetContent(UILayout.Stack(6,
                        UIText.Label("Logs"),
                        new TextComponent().SetTitle("12:04:10  pull billing:4821").SetTitleType(UITextAppearance.Caption).SetTitleColor(UIThemeColor.Muted),
                        new TextComponent().SetTitle("12:04:31  migrations ok").SetTitleType(UITextAppearance.Caption).SetTitleColor(UIThemeColor.Muted),
                        new TextComponent().SetTitle("12:08:22  12/12 probes ok").SetTitleType(UITextAppearance.Caption).SetTitleColor(UIThemeColor.Muted),
                        new TextComponent().SetTitle("12:08:40  traffic shifted").SetTitleType(UITextAppearance.Caption).SetTitleColor(UIThemeColor.Muted)
                    ))
                    .SetPlacement(18, 1, 7, 1)
                )
            ),
            columns: 24,
            note: "Each splitter re-weights only the two star spans adjacent to it, leaving the third pane's share untouched."
        );
    }

    /// <summary>
    /// A log along the bottom, in a fixed row the viewer pulls up: the row is written in pixels, the editor's star row takes the rest.
    /// </summary>
    private static ContainerComponent CreateLogGroup()
    {
        return DemoUI.CreateExample("Resizable bottom log drawer",
            new ContainerComponent("demo-split-log")
                .SetRow(1, UIGridUnit.Star())
                .AddRow(UIGridUnit.Auto())
                .AddRow(UIGridUnit.Absolute(148, min: 64, max: 280))
                .SetHeight(UILayoutLength.Absolute(340))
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
                    .SetContent(UILayout.Stack(10,
                        new TextComponent()
                            .SetIcon(DemoIcons.Outline(DemoIcons.Code))
                            .SetTitle("api-eu-west-1 / server.toml")
                            .SetTitleType(UITextAppearance.Subtitle)
                            .SetBadgeTitle("Saved")
                            .SetBadgeVariant(UIBadgeVariant.Surface),
                        new ParagraphComponent()
                            .SetDescription("region = \"eu-west\"\nreplicas = 12\nhealth_gate_seconds = 600\ndrain_timeout_seconds = 45")
                            .SetDescriptionType(UITextAppearance.Caption)
                            .SetDescriptionColor(UIThemeColor.Muted)
                    ))
                    .SetPlacement(1, 1, 24, 1)
                )
                .AddChild(new GridSplitterComponent().SetOrientation(UIOrientation.Horizontal).SetPlacement(1, 2, 24, 1))
                .AddChild(new ScrollContainerComponent()
                    .SetBackground(UIThemeColor.FromStyle(UIColorStyle.Surface))
                    .SetVerticalAlignment(UIAlignment.Stretch)
                    .SetPadding(UIThickness.All(16, 12, 16, 12))
                    .VerticalScrollOnly()
                    .SetScrollFade(true)
                    .AddChild(UILayout.Stack(4)
                        .AddChild(UIText.Label("Deployment log"))
                        .AddChild(new TextComponent().SetTitle("12:04:10  pulled image billing:4821").SetTitleType(UITextAppearance.Caption))
                        .AddChild(new TextComponent().SetTitle("12:04:31  migrations applied (3)").SetTitleType(UITextAppearance.Caption))
                        .AddChild(new TextComponent().SetTitle("12:08:22  health check passed").SetTitleType(UITextAppearance.Caption))
                        .AddChild(new TextComponent().SetTitle("12:08:40  traffic shifted to the new revision").SetTitleType(UITextAppearance.Caption))
                        .AddChild(new TextComponent().SetTitle("12:09:02  old revision drained").SetTitleType(UITextAppearance.Caption))
                    )
                    .SetPlacement(1, 3, 24, 1)
                ),
            columns: 24,
            note: "Pull the horizontal bar up or down: the log row clamps between 64 px and 280 px while the editor fills the remaining star height."
        );
    }

    /// <summary>
    /// One splitter that stacks its panes below <c>Xl</c> and places them side by side from <c>Xl</c> up, keeping each axis's split in its own band.
    /// </summary>
    private static ContainerComponent CreateResponsiveGroup()
    {
        return DemoUI.CreateExample("Responsive orientation (vertical on desktop, horizontal on tablet)",
            new ContainerComponent("demo-split-responsive")
                .SetColumn(12, UIGridUnit.Star(), xl: UIGridUnit.Auto())
                .SetColumn(24, UIGridUnit.Star(), xl: UIGridUnit.Auto())
                .SetRow(1, UIGridUnit.Star())
                .AddRow(UIGridUnit.Auto())
                .AddRow(UIGridUnit.Star(), xl: UIGridUnit.Auto())
                .SetHeight(UILayoutLength.Absolute(300), xl: UILayoutLength.Absolute(200))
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
                    .SetContent(UILayout.Stack(8,
                        UIText.Subtitle("Canvas", "Top pane below 1280 px, left pane at desktop width."),
                        UIDetails.List(("Viewport", "Adaptive"), ("Saved axis", "Per breakpoint"))
                    ))
                    .SetPlacement(new UIGridPlacement(1, 1, 24, 1), xl: new UIGridPlacement(1, 1, 11, 1))
                )
                .AddChild(new GridSplitterComponent()
                    .SetOrientation(UIOrientation.Horizontal, xl: UIOrientation.Vertical)
                    .SetPlacement(new UIGridPlacement(1, 2, 24, 1), xl: new UIGridPlacement(12, 1, 1, 1))
                )
                .AddChild(new SurfaceComponent()
                    .SetSurface(UISurfaceStyle.Surface)
                    .SetBackground(UIThemeColor.FromStyle(UIColorStyle.Surface))
                    .SetVerticalAlignment(UIAlignment.Stretch)
                    .SetBorderThickness(UIThickness.Uniform(0))
                    .SetBorderRadius(UICornerRadius.Uniform(0))
                    .SetPadding(UIThickness.Uniform(16))
                    .SetContent(UILayout.Stack(8,
                        UIText.Subtitle("Inspector", "Each axis persists its own division independently."),
                        UIDetails.List(("Selection", "edge-router"), ("Replicas", "12 healthy"))
                    ))
                    .SetPlacement(new UIGridPlacement(1, 3, 24, 1), xl: new UIGridPlacement(13, 1, 11, 1))
                ),
            columns: 24,
            note: "Switches automatically between horizontal and vertical splits across the `xl` (1280 px) breakpoint without sharing persisted ratios."
        );
    }

    private static ContainerComponent CreateColorAndDarkMatrixGroup()
        => DemoUI.CreateExample("Semantic splitter tint, coarse keyboard step & dark-theme split",
            UILayout.Columns(16,
                new ContainerComponent("demo-split-primary-matrix")
                    .SetRow(1, UIGridUnit.Star())
                    .AddRow(UIGridUnit.Auto())
                    .AddRow(UIGridUnit.Star())
                    .SetHeight(UILayoutLength.Absolute(200))
                    .SetBorderThickness(UIThickness.Uniform(1))
                    .SetBorderColor(UIThemeColor.Border)
                    .SetBorderRadius(UICornerRadius.Uniform(8))
                    .SetOverflow(UIOverflow.Hidden)
                    .AddChild(Pane("Primary bar · Step 32 px", "Focus the splitter and press Up or Down to jump 32 px per keystroke.").SetPlacement(1, 1, 24, 1))
                    .AddChild(new GridSplitterComponent()
                        .SetOrientation(UIOrientation.Horizontal)
                        .SetColor(UIThemeColor.Primary)
                        .SetStep(32)
                        .SetPlacement(1, 2, 24, 1)
                    )
                    .AddChild(Pane("Lower inspector", "Double-click the bar to restore the initial 50 / 50 division.", UISurfaceStyle.Surface).SetPlacement(1, 3, 24, 1)),
                DemoUI.CreateDarkIsland(new ContainerComponent("demo-split-dark-matrix")
                    .SetRow(1, UIGridUnit.Star())
                    .AddRow(UIGridUnit.Auto())
                    .AddRow(UIGridUnit.Star())
                    .SetHeight(UILayoutLength.Absolute(200))
                    .SetOverflow(UIOverflow.Hidden)
                    .AddChild(Pane("Dark theme · Top pane", "Surface tokens adapt automatically under SetTheme(UIThemeMode.Dark).").SetPlacement(1, 1, 24, 1))
                    .AddChild(new GridSplitterComponent()
                        .SetOrientation(UIOrientation.Horizontal)
                        .SetPlacement(1, 2, 24, 1)
                    )
                    .AddChild(Pane("Dark theme · Console output", "0 warnings · 0 errors · ready", UISurfaceStyle.Surface).SetPlacement(1, 3, 24, 1)),
                    padding: 0
                ).SetOverflow(UIOverflow.Hidden)
            ),
            columns: 24
        );
}
