using System.Collections.Generic;
using DemoApp.Controllers.Base;
using DemoApp.Controllers.Overlays.Flyout;
using DemoApp.Views.Base;
using NE.Colors;

namespace DemoApp.Views.Overlays.Flyout;

/// <summary>
/// One hanging panel and every property that can be bound to it; then what hangs off a control, and what the component leaves
/// entirely to whoever opens it.
/// </summary>
/// <remarks>
/// <c>IsOpen</c> is two-way; the preview reserves a tall box, or the runtime flips a panel placed above its anchor. A flyout has
/// no opinion about its content, and three shipped controls are already a flyout with it filled in.
/// </remarks>
internal sealed class FlyoutView : DemoComponentView, IUIViewDefinition
{
    private const string MainGroup = nameof(DemoStandardController.MainGroup);
    private const string FlyoutGroup = nameof(FlyoutController.FlyoutGroup);

    public static string ViewKey => "demo.overlays.flyout";

    protected override string ComponentRoute => "/overlays/flyout";
    protected override string Header => "demo.overlays.flyout.header";
    protected override string HeaderDescription => "demo.overlays.flyout.description";
    protected override (string Route, string Title)? ComposedIn => ("/screens/chat", "demo.nav.screens.chat");

    protected override ContainerComponent CreatePreview()
        => DemoUI.CreatePreview(frame => frame.AddChild(new FlyoutComponent()
            .BindStandard()
            .BindIsOpen<FlyoutController>(static x => x.FlyoutGroup.IsOpen)
            .BindPopupPlacement<FlyoutController>(static x => x.FlyoutGroup.FlyoutPlacement)
            .BindCloseOnBackdrop<FlyoutController>(static x => x.FlyoutGroup.CloseOnBackdrop)
            .BindCloseOnEscape<FlyoutController>(static x => x.FlyoutGroup.CloseOnEscape)
            .SetAnchor(new ButtonComponent()
                .SetVariant(UIButtonVariant.Ghost)
                .SetIcon(DemoIcons.Outline(DemoIcons.Sliders))
                .SetTitle("Filters")
            )
            // A width and nothing else: the panel already is a surface.
            .SetContent(new ContainerComponent()
                .SetWidth(UILayoutLength.Absolute(220))
                .AddChild(UILayout.Stack(8)
                    .AddChild(UIText.Label("Narrow the list"))
                    .AddChild(new TextComponent()
                        .SetTitle("All environments")
                        .SetTitleType(UITextAppearance.Body)
                    )
                    .AddChild(new TextComponent()
                        .SetTitle("Last seven days")
                        .SetTitleType(UITextAppearance.Body)
                    )
                    .AddChild(new TextComponent()
                        .SetTitle("Successful only")
                        .SetTitleType(UITextAppearance.Body)
                    )
                )
            )
            .SetPlacement(1, 1, 24, 1)
        ), contentMinHeight: 360);

    protected override ContainerComponent CreateOptions()
        => DemoUI.CreateOptions(
            DemoUI.CreateOptionSection(MainGroup, "Standard"),
            DemoUI.CreateOptionSection(FlyoutGroup, "Flyout")
        );

    protected override IVisualComponent[] CreateExamples()
        // Three short groups down one half, beside the comparison and lazy-open probe.
        => [DemoUI.CreateHalf(CreateFilterGroup(), CreateDismissGroup(), CreateDetailGroup()), DemoUI.CreateHalf(CreateLazyGroup(), CreateAgainstBuiltInGroup())];

    protected override IReadOnlyList<DemoComponentTab> CreateExtraTabs()
        => [new DemoComponentTab("styles", "demo.tab.styles", [CreatePlacementMatrixGroup()])];

    /// <summary>
    /// A handful of controls belonging to one button; pressing Apply commits the choices and closes <c>IsOpen</c> from the server.
    /// </summary>
    private static ContainerComponent CreateFilterGroup()
    {
        return DemoUI.CreateExample("Button-anchored filter panel",
            new SurfaceComponent()
                .SetContent(UILayout.Ends(
                    new FlyoutComponent()
                        .SetPopupPlacement(UIPopupPlacement.BottomStart)
                        .SetHorizontalAlignment(UIAlignment.Start)
                        .BindIsOpen<FilterPanelGroupContext>(static x => x.IsOpen, UIBindingScope.Relative)
                        .SetAnchor(new ButtonComponent()
                            .SetVariant(UIButtonVariant.Outline)
                            .SetIcon(DemoIcons.Outline(DemoIcons.Sliders))
                            .SetTitle("Filters")
                        )
                        .SetContent(new ContainerComponent()
                            .SetWidth(UILayoutLength.Absolute(240))
                            .AddChild(UILayout.Stack(10)
                                .AddChild(UIText.Label("Narrow the list"))
                                .AddChild(new SwitchComponent().SetTitle("Production only").BindValue<FilterPanelGroupContext>(static x => x.ProductionOnly, UIBindingScope.Relative))
                                .AddChild(new SwitchComponent().SetTitle("Failures only").BindValue<FilterPanelGroupContext>(static x => x.FailuresOnly, UIBindingScope.Relative))
                                .AddChild(new SeparatorComponent())
                                .AddChild(new ButtonComponent()
                                    .SetVariant(UIButtonVariant.Primary)
                                    .SetSize(UISize.Small)
                                    .SetTitle("Apply")
                                    .SetHorizontalAlignment(UIAlignment.Start)
                                    .OnClick(nameof(FlyoutController.ApplyFilterPanel))
                                )
                            )
                        ),
                    new BadgeComponent()
                        .SetVariant(UIBadgeVariant.Surface)
                        .BindTitle<FilterPanelGroupContext>(static x => x.AppliedSummary, UIBindingScope.Relative)
                )),
            context: nameof(FlyoutController.FilterPanelGroup)
        );
    }

    private static ContainerComponent CreateLazyGroup()
        => DemoUI.CreateExample("Lazy OnOpen & OnClose probe (UISurfaceLoadingMode)",
            new SurfaceComponent()
                .SetContent(UILayout.Ends(
                    UIText.Body("api-eu-west-1", "Production · eu-west"),
                    new FlyoutComponent()
                        .SetPopupPlacement(UIPopupPlacement.BottomEnd)
                        .SetHorizontalAlignment(UIAlignment.End)
                        .SetLoadingMode(UISurfaceLoadingMode.Subtle)
                        .OnOpen(nameof(FlyoutController.LoadReplicaHealthAsync))
                        .OnClose(nameof(FlyoutController.CloseReplicaHealth))
                        .SetAnchor(new ButtonComponent()
                            .SetVariant(UIButtonVariant.Outline)
                            .SetIcon(DemoIcons.Outline(DemoIcons.Refresh))
                            .SetTitle("Inspect replica latency")
                        )
                        .SetContent(new ContainerComponent()
                            .SetWidth(UILayoutLength.Absolute(260))
                            .AddChild(UILayout.Stack(8)
                                .AddChild(UIText.Label("api-eu-west-1"))
                                .AddChild(new ParagraphComponent()
                                    .BindDescription<LazyFlyoutGroupContext>(static x => x.ProbeLine, UIBindingScope.Relative)
                                    .SetDescriptionType(UITextAppearance.Body)
                                )
                            )
                        )
                )),
            note: "`OnOpen` runs an async probe while the panel shows its top loading wave (`UISurfaceLoadingMode.Subtle`); dismissing fires `OnClose`.",
            context: nameof(FlyoutController.LazyGroup)
        );

    private static ContainerComponent CreatePlacementMatrixGroup()
        => DemoUI.CreateExample("Anchor placement & panel width matrix",
            UILayout.Stack(16)
                .AddChild(UILayout.Row(12)
                    .AddChild(CreatePlacementCell("BottomStart (200 px)", UIPopupPlacement.BottomStart, 200))
                    .AddChild(CreatePlacementCell("BottomEnd (240 px)", UIPopupPlacement.BottomEnd, 240))
                    .AddChild(CreatePlacementCell("TopStart (220 px)", UIPopupPlacement.TopStart, 220))
                    .AddChild(CreatePlacementCell("RightStart (260 px)", UIPopupPlacement.RightStart, 260))
                ),
            columns: 24,
            note: "Press each anchor to inspect placement relative to the trigger button and automatic viewport flip protection."
        );

    private static FlyoutComponent CreatePlacementCell(string label, UIPopupPlacement placement, double width)
        => new FlyoutComponent()
            .SetPopupPlacement(placement)
            .SetAnchor(UIButtons.Outline(label).SetSize(UISize.Small))
            .SetContent(new ContainerComponent()
                .SetWidth(UILayoutLength.Absolute(width))
                .AddChild(UILayout.Stack(6)
                    .AddChild(UIText.Label(label))
                    .AddChild(UIText.Note($"Width {width} px · flips automatically near viewport edges."))
                )
            );

    /// <summary>
    /// A detail hanging off a row in a list, placed to the side because under is where the next row is.
    /// </summary>
    private static ContainerComponent CreateDetailGroup()
    {
        return DemoUI.CreateExample("Side-placed row detail (RightStart)",
            new SurfaceComponent()
                .SetContent(UILayout.Stack(4)
                    .AddChild(new FlyoutComponent()
                        // To the side: below is where the next row is.
                        .SetPopupPlacement(UIPopupPlacement.RightStart)
                        .SetAnchor(new ActionComponent()
                            .SetVariant(UIButtonVariant.Ghost)
                            .SetSize(UISize.Small)
                            .SetShowChevron(false)
                            .SetTitle("billing")
                            .SetDescription("Deployed 4 minutes ago")
                            .SetTrailingText("Details")
                        )
                        // A width and nothing else: the panel already is a surface, so a Surface inside it would be a second frame.
                        .SetContent(new ContainerComponent()
                            .SetWidth(UILayoutLength.Absolute(230))
                            .AddChild(UILayout.Stack(8)
                                .AddChild(UIText.Label("billing"))
                                .AddChild(new TextComponent().SetTitle("Release").SetTitleType(UITextAppearance.Caption).SetTitleColor(UIThemeColor.Muted).SetDescription("#483").SetDescriptionType(UITextAppearance.Body))
                                .AddChild(new TextComponent().SetTitle("Duration").SetTitleType(UITextAppearance.Caption).SetTitleColor(UIThemeColor.Muted).SetDescription("4 m 12 s").SetDescriptionType(UITextAppearance.Body))
                                .AddChild(new TextComponent().SetTitle("Replicas").SetTitleType(UITextAppearance.Caption).SetTitleColor(UIThemeColor.Muted).SetDescription("8 of 8").SetDescriptionType(UITextAppearance.Body))
                            )
                        )
                    )
                    .AddChild(new ActionComponent()
                        .SetVariant(UIButtonVariant.Ghost)
                        .SetSize(UISize.Small)
                        .SetShowChevron(false)
                        .SetTitle("dns")
                        .SetDescription("Rolled back")
                    )
                    .AddChild(new ActionComponent()
                        .SetVariant(UIButtonVariant.Ghost)
                        .SetSize(UISize.Small)
                        .SetShowChevron(false)
                        .SetTitle("panel")
                        .SetDescription("Waiting on approval")
                    )
                )
        );
    }

    /// <summary>
    /// The two dismissals, and the one case for turning both off: a drawer that closes from its own control alone.
    /// </summary>
    private static ContainerComponent CreateDismissGroup()
    {
        return DemoUI.CreateExample("Backdrop & Escape dismissal options",
            new SurfaceComponent()
                .SetContent(UILayout.Columns(16,
                    DemoUI.CreateLabelled("Both — press outside or Escape", new FlyoutComponent()
                        .SetPopupPlacement(UIPopupPlacement.BottomStart)
                        .SetHorizontalAlignment(UIAlignment.Start)
                        .SetAnchor(new ButtonComponent()
                            .SetVariant(UIButtonVariant.Outline)
                            .SetSize(UISize.Small)
                            .SetTitle("Ordinary")
                        )
                        // A width and nothing else: the panel already is a surface, so a Surface inside it would be a second frame.
                        .SetContent(new ContainerComponent()
                            .SetWidth(UILayoutLength.Absolute(230))
                            .AddChild(new TextComponent()
                                .SetTitle("Press anywhere else, or hit Escape.")
                                .SetTitleType(UITextAppearance.Body)
                            )
                        )
                    ),
                    DemoUI.CreateLabelled("Neither — only its own control", new FlyoutComponent()
                        .SetPopupPlacement(UIPopupPlacement.BottomStart)
                        .SetHorizontalAlignment(UIAlignment.Start)
                        .SetCloseOnBackdrop(false)
                        .SetCloseOnEscape(false)
                        .SetAnchor(new ButtonComponent()
                            .SetVariant(UIButtonVariant.Outline)
                            .SetSize(UISize.Small)
                            .SetTitle("Stays open")
                        )
                        .SetContent(new ContainerComponent()
                            .SetWidth(UILayoutLength.Absolute(230))
                            .AddChild(UILayout.Stack(10)
                                .AddChild(new ParagraphComponent()
                                    .SetDescription("Nothing outside this panel closes it — press the anchor again.")
                                    .SetDescriptionType(UITextAppearance.Body)
                                )
                            )
                        )
                    )
                ))
        );
    }

    /// <summary>
    /// The case against reaching for it: a dropdown, a context menu and a colour picker are each a filled-in flyout.
    /// </summary>
    private static ContainerComponent CreateAgainstBuiltInGroup()
    {
        return DemoUI.CreateExample("Flyout vs Select, ContextMenu & ColorInput",
            new SurfaceComponent()
                .SetContent(UILayout.Stack(14)
                    .AddChild(UIText.Label("Select — a list of options, and a value bound to the chosen one").SetTitleWrap(true))
                    .AddChild(new SelectComponent()
                        .SetPlaceholder("Pick a region")
                        .SetValue("eu-west")
                        .SetOptions(
                        [
                            new OptionItem { Id = "eu-west", Title = "Amsterdam" },
                            new OptionItem { Id = "us-east", Title = "Ashburn" },
                            new OptionItem { Id = "ap-south", Title = "Singapore" }
                        ])
                    )
                    .AddChild(UIText.Label("ContextMenu — the same panel, opened by a right-click or a long press instead").SetTitleWrap(true))
                    .AddChild(new SurfaceComponent()
                        .SetSurface(UISurfaceStyle.Tinted)
                        .SetBorderThickness(UIThickness.Uniform(0))
                        .SetContextMenu(new MenuComponent().SetItems(
                        [
                            new MenuItem { Id = "menu-release", Kind = UIMenuItemKind.Header, Title = "Release 481" },
                            new MenuItem { Id = "menu-rerun", Title = "Roll out again", Icon = DemoIcons.Outline(DemoIcons.Refresh) },
                            new MenuItem { Id = "menu-logs", Title = "Open the logs", Icon = DemoIcons.Outline(DemoIcons.Download) }
                        ])
                        )
                        .SetContent(new TextComponent()
                            .SetTitle("Right-click or long-press this panel")
                            .SetTitleType(UITextAppearance.Body)
                        )
                    )
                    .AddChild(UIText.Label("ColorInput — a picker and a palette, and a colour bound to both").SetTitleWrap(true))
                    .AddChild(new ColorInputComponent()
                        .SetValue(UIThemeColor.FromColorVariant(ColorName.AstralTeal))
                    )
                    .AddChild(UIText.Label("Flyout — anything else, and nothing decided for you").SetTitleWrap(true))
                    .AddChild(new FlyoutComponent()
                        .SetPopupPlacement(UIPopupPlacement.BottomStart)
                        .SetHorizontalAlignment(UIAlignment.Start)
                        .SetAnchor(UIButtons.Outline("Open a panel"))
                        // A width and nothing else: the panel already is a surface, so a Surface inside it would be a second frame.
                        .SetContent(new ContainerComponent()
                            .SetWidth(UILayoutLength.Absolute(230))
                            .AddChild(UILayout.Stack(8)
                                .AddChild(new ParagraphComponent()
                                    .SetDescription("Whatever the page needs. No value, no keyboard model, no list — those are what the three above already brought with them.")
                                    .SetDescriptionType(UITextAppearance.Body)
                                )
                            )
                        )
                    )
                )
        );
    }
}
