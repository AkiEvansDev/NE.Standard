using System.Collections.Generic;
using DemoApp.Controllers.Base;
using DemoApp.Controllers.Contents.Link;
using DemoApp.Views.Base;

namespace DemoApp.Views.Contents.Link;

/// <summary>
/// One link and every property that can be bound to it; then what a link is for, and the two things it is confused with.
/// </summary>
/// <remarks>Cleared, the <c>Url</c> row leaves the word drawn and going nowhere. A link is an address, so it is followed rather than dispatched — which is what separates it from the two.</remarks>
internal sealed class LinkView : DemoComponentView, IUIViewDefinition
{
    private const string MainGroup = nameof(DemoStandardController.MainGroup);
    private const string LinkGroup = nameof(LinkController.LinkGroup);
    private const string IconGroup = nameof(LinkController.IconGroup);
    private const string BadgeGroup = nameof(LinkController.BadgeGroup);

    public static string ViewKey => "demo.contents.link";

    protected override string ComponentRoute => "/contents/link";
    protected override string Header => "demo.contents.link.header";
    protected override string HeaderDescription => "demo.contents.link.description";
    protected override (string Route, string Title)? ComposedIn => ("/screens/article", "demo.nav.screens.article");

    protected override ContainerComponent CreatePreview()
        => DemoUI.CreatePreview(frame => frame.AddChild(new LinkComponent()
            .BindStandard()
            .BindUrl<LinkController>(static x => x.LinkGroup.Url)
            .BindTitle<LinkController>(static x => x.LinkGroup.Title)
            .BindTitleType<LinkController>(static x => x.LinkGroup.TitleType)
            .BindTitleColor<LinkController>(static x => x.LinkGroup.TitleColor)
            .BindIcon<LinkController>(static x => x.IconGroup.Icon)
            .BindIconColor<LinkController>(static x => x.IconGroup.IconColor)
            .BindIconSize<LinkController>(static x => x.IconGroup.IconSize)
            .BindTooltip<LinkController>(static x => x.IconGroup.Tooltip)
            .BindTooltipPlacement<LinkController>(static x => x.IconGroup.TooltipPlacement)
            .BindBadge(BadgeGroup)
            .SetPlacement(1, 1, 24, 1)
        ));

    protected override ContainerComponent CreateOptions()
        => DemoUI.CreateOptions(
            DemoUI.CreateOptionSection(MainGroup, "Standard"),
            DemoUI.CreateOptionSection(LinkGroup, "Link"),
            DemoUI.CreateOptionSection(IconGroup, "Icon & Tooltip"),
            DemoUI.CreateOptionSection(BadgeGroup, "Badge")
        );

    // The two comparisons that fit a half side by side; the sentence against its neighbour across the page, its two answers in halves.
    protected override IVisualComponent[] CreateExamples()
        => [.. DemoUI.CreateColumns([CreateUsesGroup()], [CreateAgainstButtonGroup()]), CreateAgainstMarkupGroup()];

    protected override IReadOnlyList<DemoComponentTab> CreateExtraTabs()
        => [new DemoComponentTab("styles", "demo.tab.styles", [CreateAppearanceAndDarkMatrixGroup()])];

    /// <summary>
    /// The jobs it is given: a reference under a paragraph, an address that leaves the application, and a file.
    /// </summary>
    private static ContainerComponent CreateUsesGroup()
    {
        return DemoUI.CreateExample("Standalone, external & download links",
            new SurfaceComponent()
                .SetMaxWidth(UILayoutLength.Absolute(372))
                .SetContent(UILayout.Stack(14)
                    .AddChild(new ParagraphComponent()
                        .SetTitle("Rollout paused")
                        .SetTitleType(UITextAppearance.Subtitle)
                        .SetDescription("The error rate doubled in eu-west and the scheduler stopped itself.")
                        .SetDescriptionType(UITextAppearance.Body)
                        .SetDescriptionColor(UIThemeColor.Muted)
                    )
                    .AddChild(new LinkComponent()
                        .SetTitle("The rollout plan")
                        .SetUrl("/screens/notes")
                        .SetHorizontalAlignment(UIAlignment.Start)
                    )
                    .AddChild(new LinkComponent()
                        // The glyph is what says the address is not one of this application's own pages.
                        .SetIcon(DemoIcons.Outline(DemoIcons.ExternalLink))
                        .SetTitle("Open the incident on the admin board")
                        .SetUrl("/screens/admin")
                        .SetHorizontalAlignment(UIAlignment.Start)
                    )
                    .AddChild(new LinkComponent()
                        .SetIcon(DemoIcons.Outline(DemoIcons.Download))
                        .SetTitle("db-us-east-2.snapshot")
                        .SetUrl("/screens/files")
                        .SetHorizontalAlignment(UIAlignment.Start)
                    )
                )
        );
    }

    /// <summary>
    /// The pair that look the same: a Link-typed button runs a command, a link is an address the browser owns.
    /// </summary>
    private static ContainerComponent CreateAgainstButtonGroup()
    {
        return DemoUI.CreateExample("LinkComponent vs UIButtons.Link",
            new SurfaceComponent()
                .SetMaxWidth(UILayoutLength.Absolute(372))
                .SetContent(UILayout.Stack(12)
                    .AddChild(UIText.Label("LinkComponent — an address"))
                    .AddChild(new LinkComponent()
                        .SetTitle("Read the change policy")
                        .SetUrl("/screens/article")
                        .SetHorizontalAlignment(UIAlignment.Start)
                    )
                    .AddChild(new SeparatorComponent())
                    .AddChild(UIText.Label("ButtonComponent, Type = Link — a command"))
                    .AddChild(UIButtons.Link("Request a change")
                        .SetHorizontalAlignment(UIAlignment.Start)
                        .OnClick(nameof(LinkController.RequestChange))
                    )
                ),
            context: nameof(LinkController.CommandGroup)
        );
    }

    /// <summary>
    /// Inline markup, which is what to prefer inside prose; the component is for an address outside a sentence.
    /// </summary>
    private static ContainerComponent CreateAgainstMarkupGroup()
    {
        return DemoUI.CreateExample("Inline markdown link vs standalone LinkComponent",
            new SurfaceComponent()
                .SetContent(UILayout.Columns(32,
                        DemoUI.CreateLabelled("Inside the sentence", new ParagraphComponent()
                            .SetDescription("The rollout pauses itself if the error rate doubles in any region, and the thresholds are in [the rollout plan](/screens/notes).")
                            .SetDescriptionType(UITextAppearance.Body)
                        ),
                        DemoUI.CreateLabelled("Beside it", UILayout.Stack(12,
                                new ParagraphComponent()
                                    .SetDescription("The rollout pauses itself if the error rate doubles in any region.")
                                    .SetDescriptionType(UITextAppearance.Body),
                                new LinkComponent()
                                    .SetTitle("The rollout plan")
                                    .SetUrl("/screens/notes")
                                    .SetHorizontalAlignment(UIAlignment.Start)
                            )
                        )
                    )
                ),
            columns: 24
        );
    }

    private static ContainerComponent CreateAppearanceAndDarkMatrixGroup()
        => DemoUI.CreateExample("Typography × color × badge & Dark-theme link matrix",
            UILayout.Columns(16,
                UILayout.Stack(10,
                    new LinkComponent()
                        .SetTitle("Subtitle link with badge")
                        .SetTitleType(UITextAppearance.Subtitle)
                        .SetBadgeTitle("Live")
                        .SetBadgeVariant(UIBadgeVariant.Success)
                        .SetUrl("/screens/admin")
                        .SetHorizontalAlignment(UIAlignment.Start),
                    new LinkComponent()
                        .SetIcon(DemoIcons.Outline(DemoIcons.FileText))
                        .SetTitle("Body link (Primary default)")
                        .SetUrl("/screens/article")
                        .SetHorizontalAlignment(UIAlignment.Start),
                    new LinkComponent()
                        .SetIcon(DemoIcons.Outline(DemoIcons.Alert))
                        .SetIconColor(UIThemeColor.FromStyle(UIColorStyle.Danger))
                        .SetTitle("Danger link · Incident post-mortem")
                        .SetTitleColor(UIThemeColor.FromStyle(UIColorStyle.Danger))
                        .SetUrl("/screens/notes")
                        .SetHorizontalAlignment(UIAlignment.Start),
                    new LinkComponent()
                        .SetTitle("Muted caption footer link")
                        .SetTitleType(UITextAppearance.Caption)
                        .SetTitleColor(UIThemeColor.Muted)
                        .SetUrl("/screens/settings")
                        .SetHorizontalAlignment(UIAlignment.Start)
                ),
                new SurfaceComponent()
                    .SetTheme(UIThemeMode.Dark)
                    .SetSurface(UISurfaceStyle.Background)
                    .SetPadding(UIThickness.Uniform(16))
                    .SetContent(UILayout.Stack(10,
                        UIText.Label("Dark theme links"),
                        new LinkComponent()
                            .SetIcon(DemoIcons.Outline(DemoIcons.Server))
                            .SetTitle("Open fleet console")
                            .SetUrl("/screens/admin")
                            .SetHorizontalAlignment(UIAlignment.Start),
                        new LinkComponent()
                            .SetIcon(DemoIcons.Outline(DemoIcons.Download))
                            .SetTitle("Browse snapshot archive")
                            .SetBadgeTitle("14 files")
                            .SetBadgeVariant(UIBadgeVariant.Surface)
                            .SetUrl("/screens/files")
                            .SetHorizontalAlignment(UIAlignment.Start)
                    ))
            ),
            columns: 24
        );
}
