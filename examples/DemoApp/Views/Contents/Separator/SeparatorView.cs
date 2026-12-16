using System.Collections.Generic;
using DemoApp.Controllers.Base;
using DemoApp.Controllers.Contents.Separator;
using DemoApp.Views.Base;

namespace DemoApp.Views.Contents.Separator;

/// <summary>
/// One rule and every property that can be bound to it; then what a rule is for.
/// </summary>
/// <remarks>The preview draws it between two lines of text, since a rule alone in a frame makes every row unreadable; a vertical one needs the <c>Height</c> row. A rule states that two things belong to different groups, which the space between them usually already says: it earns its ink where there is no room to spend on space.</remarks>
internal sealed class SeparatorView : DemoComponentView, IUIViewDefinition
{
    private const string MainGroup = nameof(DemoStandardController.MainGroup);
    private const string SeparatorGroup = nameof(SeparatorController.SeparatorGroup);

    public static string ViewKey => "demo.contents.separator";

    protected override string ComponentRoute => "/contents/separator";
    protected override string Header => "demo.contents.separator.header";
    protected override string HeaderDescription => "demo.contents.separator.description";
    protected override (string Route, string Title)? ComposedIn => ("/screens/checkout", "demo.nav.screens.checkout");

    protected override ContainerComponent CreatePreview()
        => DemoUI.CreatePreview(frame => frame.AddChild(new StackPanelComponent()
            // A stack, not the frame's grid rows: a taller container hands its slack to its tracks.
            .BindOrientation<SeparatorController>(static x => x.SeparatorGroup.PreviewOrientation)
            .SetSpacing(4)
            .AddChild(new TextComponent()
                .SetTitle("Everything before the rule")
                .SetTitleType(UITextAppearance.Body)
            )
            .AddChild(new SeparatorComponent()
                .BindStandard()
                .BindOrientation<SeparatorController>(static x => x.SeparatorGroup.Orientation)
                .BindTitle<SeparatorController>(static x => x.SeparatorGroup.Title)
                .BindColor<SeparatorController>(static x => x.SeparatorGroup.Color)
            )
            .AddChild(new TextComponent()
                .SetTitle("Everything after it")
                .SetTitleType(UITextAppearance.Body)
            )
            .SetPlacement(1, 1, 24, 1)
        ), contentMinHeight: 140);

    protected override ContainerComponent CreateOptions()
        => DemoUI.CreateOptions(
            DemoUI.CreateOptionSection(MainGroup, "Standard"),
            DemoUI.CreateOptionSection(SeparatorGroup, "Separator")
        );

    protected override IVisualComponent[] CreateExamples()
        // The menu beside the two short groups stacked, as tall together: paired, the labelled rule stood alone in a row of its own.
        => [CreateSectionsGroup(), DemoUI.CreateHalf(CreateRowGroup(), CreateLabelledGroup())];

    protected override IReadOnlyList<DemoComponentTab> CreateExtraTabs()
        => [new DemoComponentTab("styles", "demo.tab.styles", [CreateColorAndDarkMatrixGroup()])];

    /// <summary>
    /// Down a column, which is what it is for: a menu, a settings panel, a form of several parts.
    /// </summary>
    private static ContainerComponent CreateSectionsGroup()
    {
        return DemoUI.CreateExample("Horizontal section divider",
            new SurfaceComponent()
                .SetSurface(UISurfaceStyle.Surface)
                .SetWidth(UILayoutLength.Absolute(260))
                .SetPadding(UIThickness.Uniform(6))
                .SetContent(UILayout.Stack(2)
                    .AddChild(new ActionComponent()
                        .SetVariant(UIButtonVariant.Ghost)
                        .SetSize(UISize.Small)
                        .SetShowChevron(false)
                        .SetIcon(DemoIcons.Outline(DemoIcons.Edit))
                        .SetTitle("Rename")
                    )
                    .AddChild(new ActionComponent()
                        .SetVariant(UIButtonVariant.Ghost)
                        .SetSize(UISize.Small)
                        .SetShowChevron(false)
                        .SetIcon(DemoIcons.Outline(DemoIcons.Copy))
                        .SetTitle("Duplicate")
                    )
                    .AddChild(new SeparatorComponent())
                    .AddChild(new ActionComponent()
                        .SetVariant(UIButtonVariant.Ghost)
                        .SetSize(UISize.Small)
                        .SetShowChevron(false)
                        .SetIcon(DemoIcons.Outline(DemoIcons.Download))
                        .SetTitle("Export")
                    )
                    .AddChild(new SeparatorComponent())
                    .AddChild(new ActionComponent()
                        .SetVariant(UIButtonVariant.Ghost)
                        .SetSize(UISize.Small)
                        .SetShowChevron(false)
                        .SetIcon(DemoIcons.Outline(DemoIcons.Alert))
                        .SetTitle("Delete")
                        .SetTitleColor(UIThemeColor.FromStyle(UIColorStyle.Danger))
                        .SetIconColor(UIThemeColor.FromStyle(UIColorStyle.Danger))
                    )
                )
        );
    }

    /// <summary>
    /// Across a row: a strip of readings, with a hairline saying each number is its own.
    /// </summary>
    private static ContainerComponent CreateRowGroup()
    {
        return DemoUI.CreateExample("Vertical toolbar divider",
            new SurfaceComponent()
                .SetContent(new StackPanelComponent()
                    .SetOrientation(UIOrientation.Horizontal)
                    .SetWrap(true)
                    .SetSpacing(16)
                    .AddChild(new TextComponent()
                        .SetTitle("47")
                        .SetTitleType(UITextAppearance.Subtitle)
                        .SetDescription("Deploys")
                        .SetDescriptionType(UITextAppearance.Caption)
                        .SetDescriptionColor(UIThemeColor.Muted)
                    )
                    // A vertical rule has no content to take a height from, so it is given one.
                    .AddChild(new SeparatorComponent()
                        .SetOrientation(UIOrientation.Vertical)
                        .SetHeight(UILayoutLength.Absolute(38))
                    )
                    .AddChild(new TextComponent()
                        .SetTitle("2")
                        .SetTitleType(UITextAppearance.Subtitle)
                        .SetDescription("Rolled back")
                        .SetDescriptionType(UITextAppearance.Caption)
                        .SetDescriptionColor(UIThemeColor.Muted)
                    )
                    .AddChild(new SeparatorComponent()
                        .SetOrientation(UIOrientation.Vertical)
                        .SetHeight(UILayoutLength.Absolute(38))
                    )
                    .AddChild(new TextComponent()
                        .SetTitle("99.94%")
                        .SetTitleType(UITextAppearance.Subtitle)
                        .SetDescription("Availability")
                        .SetDescriptionType(UITextAppearance.Caption)
                        .SetDescriptionColor(UIThemeColor.Muted)
                    )
                )
        );
    }

    /// <summary>
    /// The rule carrying a word, which makes it a heading: the line runs to both edges and the caption sits in the break.
    /// </summary>
    private static ContainerComponent CreateLabelledGroup()
    {
        return DemoUI.CreateExample("Labeled divider",
            new SurfaceComponent()
                .SetMaxWidth(UILayoutLength.Absolute(352))
                .SetContent(UILayout.Stack(12)
                    .AddChild(new TextComponent()
                        .SetTitle("Billing")
                        .SetTitleType(UITextAppearance.Body)
                        .SetDescription("Two regions, eight replicas")
                        .SetDescriptionType(UITextAppearance.Caption)
                        .SetDescriptionColor(UIThemeColor.Muted)
                    )
                    .AddChild(new SeparatorComponent()
                        .SetTitle("Danger zone")
                        .SetColor(UIThemeColor.FromStyle(UIColorStyle.Danger))
                    )
                    .AddChild(new ButtonComponent()
                        .SetVariant(UIButtonVariant.Danger)
                        .SetIcon(DemoIcons.Outline(DemoIcons.Alert))
                        .SetTitle("Delete this service")
                        .SetHorizontalAlignment(UIAlignment.Start)
                    )
                )
        );
    }

    private static ContainerComponent CreateColorAndDarkMatrixGroup()
        => DemoUI.CreateExample("Semantic rule colors, titled dividers & Dark-theme dividers",
            UILayout.Columns(16,
                UILayout.Stack(14,
                    new SeparatorComponent().SetTitle("Default border"),
                    new SeparatorComponent().SetTitle("Primary section").SetColor(UIThemeColor.Primary),
                    new SeparatorComponent().SetTitle("Warning freeze").SetColor(UIThemeColor.FromStyle(UIColorStyle.Warning)),
                    new SeparatorComponent().SetTitle("Danger zone").SetColor(UIThemeColor.FromStyle(UIColorStyle.Danger))
                ),
                new SurfaceComponent()
                    .SetTheme(UIThemeMode.Dark)
                    .SetSurface(UISurfaceStyle.Background)
                    .SetPadding(UIThickness.Uniform(16))
                    .SetContent(UILayout.Stack(12,
                        UIText.Caption("eu-west-1", "12 replicas"),
                        new SeparatorComponent().SetTitle("Failover boundary"),
                        UIText.Caption("us-east-2", "8 standby replicas")
                    ))
            ),
            columns: 24
        );
}
