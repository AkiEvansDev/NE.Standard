using System.Collections.Generic;
using DemoApp.Controllers.Actions.ButtonGroup;
using DemoApp.Controllers.Base;
using DemoApp.Views.Base;

namespace DemoApp.Views.Actions.ButtonGroup;

/// <summary>
/// One strip of three views, and every property that can be bound to it; then the places a strip of segments is written: a view
/// switched by icons in a toolbar, a period chosen by word, and a strip standing beside a field.
/// </summary>
/// <remarks>
/// <c>SelectedKey</c> is two-way; the segments themselves are items, so their look is the template's and not a row here. The
/// examples are not bound: they show the shapes, and each strip keeps its own current segment.
/// </remarks>
internal sealed class ButtonGroupView : DemoComponentView, IUIViewDefinition
{
    private const string MainGroup = nameof(DemoStandardController.MainGroup);
    private const string SegmentGroup = nameof(ButtonGroupController.SegmentGroup);
    private const string BorderGroup = nameof(ButtonGroupController.BorderGroup);

    public static string ViewKey => "demo.actions.button-group";

    protected override string ComponentRoute => "/actions/button-group";
    protected override string Header => "demo.actions.button-group.header";
    protected override string HeaderDescription => "demo.actions.button-group.description";

    protected override ContainerComponent CreatePreview()
        => DemoUI.CreatePreview(frame => frame.AddChild(new ButtonGroupComponent()
            .BindStandard()
            .BindSelectedKey<ButtonGroupController>(static x => x.SegmentGroup.SelectedKey)
            .BindSize<ButtonGroupController>(static x => x.SegmentGroup.Size)
            .BindSelectionStyle<ButtonGroupController>(static x => x.SegmentGroup.SelectionStyle)
            .BindPadding<ButtonGroupController>(static x => x.SegmentGroup.Padding)
            .BindBackground<ButtonGroupController>(static x => x.SegmentGroup.Background)
            .BindBorder(BorderGroup)
            .SetItems([
                new ButtonItem { Id = SegmentGroupContext.ListKey, Icon = DemoIcons.Outline(DemoIcons.List), Title = "List" },
                new ButtonItem { Id = SegmentGroupContext.BoardKey, Icon = DemoIcons.Outline(DemoIcons.LayoutDashboard), Title = "Board" },
                new ButtonItem { Id = SegmentGroupContext.TimelineKey, Icon = DemoIcons.Outline(DemoIcons.History), Title = "Timeline" }
            ])
            .SetPlacement(1, 1, 24, 1)
        ));

    protected override ContainerComponent CreateOptions()
        => DemoUI.CreateOptions(
            DemoUI.CreateOptionSection(MainGroup, "Standard"),
            DemoUI.CreateOptionSection(SegmentGroup, "Group"),
            DemoUI.CreateOptionSection(BorderGroup, "Border")
        );

    protected override IVisualComponent[] CreateExamples()
        => [.. DemoUI.CreateColumns([CreateToolbarGroup()], [CreatePeriodGroup()]), CreateFieldGroup()];

    protected override IReadOnlyList<DemoComponentTab> CreateExtraTabs()
        => [new DemoComponentTab("styles", "demo.tab.styles", [CreateSizeAndDarkMatrixGroup()])];

    /// <summary>
    /// The shape the control exists for: how a list is shown, chosen by glyph at the end of a toolbar.
    /// </summary>
    private static ContainerComponent CreateToolbarGroup()
    {
        return DemoUI.CreateExample("Single-select view switcher",
            new SurfaceComponent()
                .SetSurface(UISurfaceStyle.Surface)
                .SetPadding(UIThickness.All(12, 8, 12, 8))
                .SetContent(UILayout.Ends(
                    new TextComponent()
                        .SetTitle("Deploys")
                        .SetDescription("48 in the last day")
                        .SetDescriptionType(UITextAppearance.Caption),
                    new ButtonGroupComponent()
                        .SetSize(UISize.Small)
                        .SetSelectedKey("list")
                        .SetItems([
                            new ButtonItem { Id = "list", Icon = DemoIcons.Outline(DemoIcons.List), Tooltip = "List" },
                            new ButtonItem { Id = "board", Icon = DemoIcons.Outline(DemoIcons.LayoutDashboard), Tooltip = "Board" },
                            new ButtonItem { Id = "timeline", Icon = DemoIcons.Outline(DemoIcons.History), Tooltip = "Timeline" }
                        ])
                    )
                ),
            note: "Glyphs alone, with the word in the tooltip: a strip at a toolbar's end is read by its pictures."
        );
    }

    /// <summary>
    /// Words rather than glyphs, one of them unavailable: a segment that cannot be chosen stays in the strip and takes no press.
    /// </summary>
    private static ContainerComponent CreatePeriodGroup()
    {
        return DemoUI.CreateExample("Segmented range selector",
            UILayout.Stack(12)
                .AddChild(new ButtonGroupComponent()
                    .SetSelectedKey("week")
                    .SetItems([
                        new ButtonItem { Id = "day", Title = "Day" },
                        new ButtonItem { Id = "week", Title = "Week" },
                        new ButtonItem { Id = "month", Title = "Month" },
                        new ButtonItem { Id = "year", Title = "Year", Enabled = false, Tooltip = "Not enough history yet" }
                    ])
                )
                .AddChild(new ButtonGroupComponent()
                    .SetSize(UISize.Large)
                    .SetSelectedKey("staging")
                    .SetSelectionStyle(UISelectionStyle.Ground(UIThemeColor.Accent))
                    .SetItems([
                        new ButtonItem { Id = "dev", Icon = DemoIcons.Outline(DemoIcons.Edit), Title = "Development" },
                        new ButtonItem { Id = "staging", Icon = DemoIcons.Outline(DemoIcons.Cloud), Title = "Staging" },
                        new ButtonItem { Id = "prod", Icon = DemoIcons.Outline(DemoIcons.Shield), Title = "Production" }
                    ])
                ),
            note: "The first at the ordinary size with a disabled year; the second large, with the accent as the chosen ground."
        );
    }

    /// <summary>
    /// A strip beside a field, on the field's own ground, so the two read as one row.
    /// </summary>
    /// <remarks>The field is Filled: a lone field beside its own controls, not a form whose fields stack.</remarks>
    private static ContainerComponent CreateFieldGroup()
    {
        return DemoUI.CreateExample("Attached to an input field",
            new ContainerComponent()
                .SetColumn(24, UIGridUnit.Auto())
                .AddChild(new TextInputComponent()
                    .SetAppearance(UIInputAppearance.Filled)
                    .SetTitle("Search deploys")
                    .SetSearch("Service, version or region")
                    .SetPlacement(1, 1, 23, 1)
                )
                .AddChild(new ButtonGroupComponent()
                    .SetVerticalAlignment(UIAlignment.End)
                    .SetMargin(UIThickness.All(8, 0, 0, 0))
                    .SetSelectedKey("all")
                    .SetItems([
                        new ButtonItem { Id = "all", Title = "All" },
                        new ButtonItem { Id = "failed", Title = "Failed" }
                    ])
                    .SetPlacement(24, 1, 1, 1)
                ),
            columns: 24,
            note: "The group sits at the far end of the row the field fills, which is only a row once it has the page's width."
        );
    }

    private static ContainerComponent CreateSizeAndDarkMatrixGroup()
        => DemoUI.CreateExample("Size × SelectionStyle & Dark-theme segmented matrix",
            UILayout.Columns(16,
                UILayout.Stack(12,
                    new ButtonGroupComponent()
                        .SetSize(UISize.Small)
                        .SetSelectedKey("1h")
                        .SetItems([
                            new ButtonItem { Id = "15m", Title = "15 m" },
                            new ButtonItem { Id = "1h", Title = "1 h" },
                            new ButtonItem { Id = "24h", Title = "24 h" }
                        ]),
                    new ButtonGroupComponent()
                        .SetSize(UISize.Medium)
                        .SetSelectionStyle(UISelectionStyle.Ground(UIThemeColor.Primary))
                        .SetSelectedKey("eu")
                        .SetItems([
                            new ButtonItem { Id = "eu", Icon = DemoIcons.Outline(DemoIcons.Region), Title = "Europe" },
                            new ButtonItem { Id = "us", Icon = DemoIcons.Outline(DemoIcons.Region), Title = "Americas" },
                            new ButtonItem { Id = "ap", Icon = DemoIcons.Outline(DemoIcons.Region), Title = "Asia" }
                        ])
                ),
                new SurfaceComponent()
                    .SetTheme(UIThemeMode.Dark)
                    .SetSurface(UISurfaceStyle.Background)
                    .SetPadding(UIThickness.Uniform(16))
                    .SetContent(UILayout.Stack(12,
                        UIText.Label("Dark theme segmented controls"),
                        new ButtonGroupComponent()
                            .SetSelectedKey("board")
                            .SetItems([
                                new ButtonItem { Id = "list", Icon = DemoIcons.Outline(DemoIcons.List), Title = "List" },
                                new ButtonItem { Id = "board", Icon = DemoIcons.Outline(DemoIcons.LayoutDashboard), Title = "Board" },
                                new ButtonItem { Id = "feed", Icon = DemoIcons.Outline(DemoIcons.History), Title = "Feed" }
                            ]),
                        new ButtonGroupComponent()
                            .SetSelectionStyle(UISelectionStyle.Ground(UIThemeColor.Primary))
                            .SetSelectedKey("live")
                            .SetItems([
                                new ButtonItem { Id = "live", Title = "Live" },
                                new ButtonItem { Id = "replay", Title = "Replay" }
                            ])
                    ))
            ),
            columns: 24
        );
}
