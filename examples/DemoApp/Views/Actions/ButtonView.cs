using System.Collections.Generic;
using DemoApp.Controllers.Actions;
using DemoApp.Controllers.Base;
using DemoApp.Views.Base;

namespace DemoApp.Views.Actions;

/// <summary>
/// One button and every property that can be bound to it, through <see cref="DemoButtonBindings"/>; then buttons in the shapes they
/// are actually written in.
/// </summary>
/// <remarks>
/// <c>SubmitFormId</c> has no row: there is no form on this page for it to name. The examples walk no enum; what is left is what a
/// property cannot hold, such as which button of a pair is filled. What a press runs is the Commands page's.
/// </remarks>
internal sealed class ButtonView : DemoComponentView, IUIViewDefinition
{
    private const string MainGroup = nameof(DemoStandardController.MainGroup);
    private const string ButtonGroup = nameof(ButtonController.ButtonGroup);
    private const string LabelGroup = nameof(ButtonController.LabelGroup);
    private const string BorderGroup = nameof(ButtonController.BorderGroup);

    public static string ViewKey => "demo.actions.button";

    protected override string ComponentRoute => "/actions/button";
    protected override string Header => "demo.actions.button.header";
    protected override string HeaderDescription => "demo.actions.button.description";
    protected override (string Route, string Title)? ComposedIn => ("/mechanisms/commands", "demo.nav.mechanisms.commands");

    protected override ContainerComponent CreatePreview()
        => DemoUI.CreatePreview(frame => frame.AddChild(
            DemoButtonBindings.Bind(new ButtonComponent(), ButtonGroup, LabelGroup, BorderGroup)
                .SetPlacement(1, 1, 24, 1)
        ));

    protected override ContainerComponent CreateOptions()
        => DemoUI.CreateOptions(
            DemoUI.CreateOptionSection(MainGroup, "Standard"),
            DemoUI.CreateOptionSection(ButtonGroup, "Button"),
            DemoUI.CreateOptionSection(LabelGroup, "Label"),
            DemoUI.CreateOptionSection(BorderGroup, "Border")
        );

    protected override IVisualComponent[] CreateExamples()
        // The pairs beside the two short groups stacked, as tall together; the three hosts across the page, three to a row.
        => [CreatePairsGroup(), DemoUI.CreateHalf(CreateChoiceGroup(), CreateTogglesGroup()), CreateHostsGroup(), CreateShortcutsGroup()];

    protected override IReadOnlyList<DemoComponentTab> CreateExtraTabs()
        => [new DemoComponentTab("styles", "demo.tab.styles", [CreateVariantSizeStateMatrixGroup()])];

    /// <summary>
    /// A type says which button of the pair to press: one filled per group, the rest bare.
    /// </summary>
    private static ContainerComponent CreatePairsGroup()
    {
        return DemoUI.CreateExample("Primary & secondary button pairs",
            // On a panel at one width: the rule only reads when the pairs share a right edge.
            new SurfaceComponent()
                .SetContent(UILayout.Stack(16)
                    .AddChild(DemoUI.CreateLabelled("Saving something", UIButtons.Pair(UIButtons.Ghost("Cancel"), UIButtons.Primary("Save changes"))))
                    .AddChild(DemoUI.CreateLabelled("Throwing something away", UIButtons.Pair(
                        UIButtons.Ghost("Keep it"),
                        UIButtons.Danger("Delete server", DemoIcons.Outline(DemoIcons.Alert))
                            )
                        )
                    )
                    .AddChild(DemoUI.CreateLabelled("Two ways on, one of them the usual one", UIButtons.Pair(
                        UIButtons.Ghost("Use a password"),
                        UIButtons.Primary("Sign in with SSO", DemoIcons.Outline(DemoIcons.Lock))
                            )
                        )
                    )
                    .AddChild(DemoUI.CreateLabelled("Leaving with something unsaved", UIButtons.Pair(UIButtons.Ghost("Discard"), UIButtons.Primary("Keep editing"))))
                ),
            note: "`UIButtons.Pair` places the safe cancel action first and the committing primary action at the trailing edge."
        );
    }

    /// <summary>
    /// The one case a button needs its whole text body: a choice between things that each need a sentence.
    /// </summary>
    private static ContainerComponent CreateChoiceGroup()
    {
        return DemoUI.CreateExample("Icons, descriptions & badges on buttons",
            UILayout.Stack(8)
                .AddChild(new ButtonComponent()
                    .SetVariant(UIButtonVariant.Outline)
                    .SetHorizontalAlignment(UIAlignment.Stretch)
                    .SetTextAlignment(UITextAlignment.Start)
                    .SetIcon(DemoIcons.Outline(DemoIcons.Check))
                    .SetTitle("Standard")
                    .SetDescription("2 vCPU, 4 GB memory, 80 GB disk, €18 a seat.")
                    .SetDescriptionType(UITextAppearance.Caption)
                    .SetBadgeTitle("Current")
                    .SetBadgeVariant(UIBadgeVariant.Surface)
                )
                // Surface, not a status colour: a badge sits on the control's fill and has to read on any ground.
                .AddChild(new ButtonComponent()
                    .SetVariant(UIButtonVariant.Primary)
                    .SetHorizontalAlignment(UIAlignment.Stretch)
                    .SetTextAlignment(UITextAlignment.Start)
                    .SetIcon(DemoIcons.Outline(DemoIcons.Star))
                    .SetTitle("Pro")
                    .SetDescription("4 vCPU, 16 GB memory, 240 GB disk, €64 a seat.")
                    .SetDescriptionType(UITextAppearance.Caption)
                    .SetBadgeTitle("Recommended")
                    .SetBadgeVariant(UIBadgeVariant.Surface)
                )
                .AddChild(new ButtonComponent()
                    .SetVariant(UIButtonVariant.Outline)
                    .SetHorizontalAlignment(UIAlignment.Stretch)
                    .SetTextAlignment(UITextAlignment.Start)
                    .SetIcon(DemoIcons.Outline(DemoIcons.Shield))
                    .SetTitle("Dedicated")
                    .SetDescription("16 vCPU, 64 GB memory, 960 GB disk, €290 a seat.")
                    .SetDescriptionType(UITextAppearance.Caption)
                    .SetBadgeTitle("Talk to us")
                    .SetBadgeVariant(UIBadgeVariant.Info)
                )
                .AddChild(DemoUI.CreateLabelled("Icon-only buttons with a count badge", UILayout.Row(8,
                            new ButtonComponent()
                                .SetVariant(UIButtonVariant.Outline)
                                .SetIcon(DemoIcons.Outline(DemoIcons.Mail))
                                .SetTooltip("Unread messages")
                                .SetBadgeTitle("4")
                                .SetBadgeVariant(UIBadgeVariant.Primary),
                            new ButtonComponent()
                                .SetVariant(UIButtonVariant.Ghost)
                                .SetIcon(DemoIcons.Outline(DemoIcons.Bell))
                                .SetTooltip("Active alerts")
                                .SetBadgeTitle("12")
                                .SetBadgeVariant(UIBadgeVariant.Danger),
                            new SplitButtonComponent()
                                .SetVariant(UIButtonVariant.Outline)
                                .SetIcon(DemoIcons.Outline(DemoIcons.Filter))
                                .SetTooltip("Saved filters")
                                .SetBadgeTitle("2")
                                .SetBadgeVariant(UIBadgeVariant.Surface)
                                .SetItems([
                                    new MenuItem { Id = "open", Title = "Open incidents", IsContent = true },
                                    new MenuItem { Id = "mine", Title = "Assigned to me", IsContent = true }
                                ])
                        )
                    )
                )
        );
    }

    /// <summary>
    /// The places a button is put rather than laid out: a card's header band and its footer, a row's end, and across the body it
    /// is in — stretched, the one alignment a button has to be asked for; everywhere else it is as wide as its label.
    /// </summary>
    private static ContainerComponent CreateHostsGroup()
    {
        return DemoUI.CreateExample("Alignment & toolbar placement",
            // Three equal columns stretching to a shared baseline across the full width.
            UILayout.Columns(16,
                UILayout.Stack(10)
                    .AddChild(UIText.Label("In a card — its header band and its footer"))
                    .AddChild(new CardComponent()
                        .ConfigureDefaultHeader(header => header
                            .SetIcon(DemoIcons.FileText)
                            .SetTitle("Release 2.4")
                            .SetDescription("Scheduled for Friday")
                        )
                        // The header's own slot, so the control acts on the card rather than on its content.
                        .SetHeaderAction(new ButtonComponent()
                            .SetVariant(UIButtonVariant.Ghost)
                            .SetIcon(DemoIcons.Outline(DemoIcons.Close))
                            .SetTooltip("Dismiss")
                        )
                        .SetContent(new ParagraphComponent()
                            .SetDescription("The rollout pauses itself if the error rate doubles in any region.")
                            .SetDescriptionType(UITextAppearance.Body)
                        )
                        .SetFooter(new StackPanelComponent()
                            .SetOrientation(UIOrientation.Horizontal)
                            .SetSpacing(8)
                            .AddChild(UIButtons.Primary("Approve"))
                            .AddChild(UIButtons.Ghost("View notes"))
                        )
                    ),
                UILayout.Stack(10)
                    .AddChild(UIText.Label("At the end of a row"))
                    .AddChild(new SurfaceComponent()
                        .SetContent(UILayout.Stack(12)
                            .AddChild(UILayout.Ends(
                                new TextComponent()
                                    .SetIcon(DemoIcons.Bell)
                                    .SetTitle("Deploy notifications")
                                    .SetTitleType(UITextAppearance.Body)
                                    .SetDescription("Mailed to on-call")
                                    .SetDescriptionType(UITextAppearance.Caption)
                                    .SetDescriptionColor(UIThemeColor.Muted),
                                // Small, so the button keeps the row's height instead of setting it.
                                new ButtonComponent()
                                    .SetVariant(UIButtonVariant.Ghost)
                                    .SetSize(UISize.Small)
                                    .SetTitle("Change")
                            ))
                            .AddChild(new SeparatorComponent())
                            .AddChild(UILayout.Ends(
                                new TextComponent()
                                    .SetIcon(DemoIcons.Shield)
                                    .SetTitle("Audit log export")
                                    .SetTitleType(UITextAppearance.Body)
                                    .SetDescription("Daily JSON archive")
                                    .SetDescriptionType(UITextAppearance.Caption)
                                    .SetDescriptionColor(UIThemeColor.Muted),
                                new ButtonComponent()
                                    .SetVariant(UIButtonVariant.Ghost)
                                    .SetSize(UISize.Small)
                                    .SetTitle("Export")
                            ))
                            .AddChild(new SeparatorComponent())
                            .AddChild(UILayout.Ends(
                                new TextComponent()
                                    .SetIcon(DemoIcons.Lock)
                                    .SetTitle("API keys")
                                    .SetTitleType(UITextAppearance.Body)
                                    .SetDescription("Three active tokens")
                                    .SetDescriptionType(UITextAppearance.Caption)
                                    .SetDescriptionColor(UIThemeColor.Muted),
                                new ButtonComponent()
                                    .SetVariant(UIButtonVariant.Ghost)
                                    .SetSize(UISize.Small)
                                    .SetTitle("Manage")
                            ))
                        )
                    ),
                UILayout.Stack(10)
                    .AddChild(UIText.Label("Filling the thing it is in"))
                    .AddChild(new CardComponent()
                        .ConfigureDefaultHeader(header => header
                            .SetTitle("Sign in")
                            .SetDescription("Continue to the admin panel")
                        )
                        .SetContent(UILayout.Stack(8)
                            .AddChild(new ButtonComponent()
                                .SetVariant(UIButtonVariant.Primary)
                                .SetHorizontalAlignment(UIAlignment.Stretch)
                                .SetIcon(DemoIcons.Outline(DemoIcons.Lock))
                                .SetTitle("Continue with SSO")
                            )
                            .AddChild(new ButtonComponent()
                                .SetVariant(UIButtonVariant.Outline)
                                .SetHorizontalAlignment(UIAlignment.Stretch)
                                .SetTitle("Use a password")
                            )
                            // Link is the type for a button that has to read as prose rather than as a box.
                            .AddChild(new ButtonComponent()
                                .SetVariant(UIButtonVariant.Link)
                                .SetSize(UISize.Small)
                                .SetTitle("I cannot sign in")
                            )
                        )
                    )
            ),
            columns: 24
        );
    }

    /// <summary>
    /// A toggle stays down: <c>Pressed</c> makes a button one, and a press flips it without a command.
    /// </summary>
    private static ContainerComponent CreateTogglesGroup()
    {
        return DemoUI.CreateExample("Pressed toggle state",
            UILayout.Row(4,
                UIButtons.Ghost("Unread", DemoIcons.Outline(DemoIcons.Mail)).SetPressed(true),
                UIButtons.Ghost("Starred", DemoIcons.Outline(DemoIcons.Star)).SetPressed(false),
                UIButtons.Ghost("Has files", DemoIcons.Outline(DemoIcons.File)).SetPressed(false)
            ),
            columns: 24,
            note: "Pressed turns a button into a toggle: it wears the selected ground while it is down, a press flips it, and bound two-way the state goes back to the controller."
        );
    }

    /// <summary>
    /// A chord presses a button from anywhere on the page, as a menu entry's does, and its tooltip says which, in the reader's
    /// platform's words: after the tooltip it wrote, else after its label.
    /// </summary>
    private static ContainerComponent CreateShortcutsGroup()
    {
        return DemoUI.CreateExample("Keyboard shortcuts",
            UILayout.Row(4,
                UIButtons.Ghost("Bold").SetPressed(false).SetShortcut("Ctrl+B"),
                UIButtons.Ghost("Italic").SetPressed(false).SetShortcut("Ctrl+I"),
                new ButtonComponent()
                    .SetVariant(UIButtonVariant.Ghost)
                    .SetIcon(DemoIcons.Outline(DemoIcons.Star))
                    .SetTooltip("Star the draft")
                    .SetPressed(false)
                    .SetShortcut("Alt+S")
            ),
            columns: 24,
            note: "`SetShortcut(\"Ctrl+B\")` binds a global keyboard chord on any button and displays the platform key in its tooltip."
        );
    }

    private static ContainerComponent CreateVariantSizeStateMatrixGroup()
        => DemoUI.CreateExample("Variant × Size × Loading/Shape & Dark-theme button matrix",
            UILayout.Stack(16,
                DemoUI.CreateLabelled("Variants (Primary · Outline · Ghost · Danger · Link)",
                    UILayout.Row(8,
                        new ButtonComponent().SetVariant(UIButtonVariant.Primary).SetIcon(DemoIcons.Outline(DemoIcons.Upload)).SetTitle("Primary"),
                        new ButtonComponent().SetVariant(UIButtonVariant.Outline).SetIcon(DemoIcons.Outline(DemoIcons.Refresh)).SetTitle("Outline"),
                        new ButtonComponent().SetVariant(UIButtonVariant.Ghost).SetIcon(DemoIcons.Outline(DemoIcons.Edit)).SetTitle("Ghost"),
                        new ButtonComponent().SetVariant(UIButtonVariant.Danger).SetIcon(DemoIcons.Outline(DemoIcons.Alert)).SetTitle("Danger"),
                        new ButtonComponent().SetVariant(UIButtonVariant.Link).SetTitle("Link action")
                    ).SetWrap(true)
                ),
                DemoUI.CreateLabelled("Sizes, Circle icon-only, Loading (Ring vs Dots) & Disabled",
                    UILayout.Row(8,
                        new ButtonComponent().SetVariant(UIButtonVariant.Outline).SetSize(UISize.Small).SetTitle("Small"),
                        new ButtonComponent().SetVariant(UIButtonVariant.Outline).SetSize(UISize.Medium).SetTitle("Medium"),
                        new ButtonComponent().SetVariant(UIButtonVariant.Outline).SetSize(UISize.Large).SetTitle("Large"),
                        new ButtonComponent().SetVariant(UIButtonVariant.Primary).SetShape(UIShape.Circle).SetIcon(DemoIcons.Outline(DemoIcons.Add)).SetTooltip("Circle primary"),
                        new ButtonComponent().SetVariant(UIButtonVariant.Outline).SetShape(UIShape.Circle).SetIcon(DemoIcons.Outline(DemoIcons.Search)).SetTooltip("Circle outline"),
                        new ButtonComponent().SetVariant(UIButtonVariant.Primary).SetLoading(true).SetTitle("Ring loading"),
                        new ButtonComponent().SetVariant(UIButtonVariant.Outline).SetLoading(true).SetLoadingStyle(UILoadingStyle.Dots).SetTitle("Dots loading"),
                        new ButtonComponent().SetVariant(UIButtonVariant.Primary).SetEnabled(false).SetTitle("Disabled")
                    ).SetWrap(true)
                ),
                DemoUI.CreateLabelled("Card tooltips (TooltipImagePlacement.Start vs Top)",
                    UILayout.Row(8,
                        new ButtonComponent("card-tooltip-start")
                            .SetVariant(UIButtonVariant.Outline)
                            .SetIcon(DemoIcons.Outline(DemoIcons.Server))
                            .SetTitle("Card · Start")
                            .SetTooltipTitle("Harbour Gateway")
                            .SetTooltipImage(DemoImages.SunsetRuins)
                            .SetTooltip("64 × 64 px rounded square beside heading and **inline markup**."),
                        new ButtonComponent("card-tooltip-top")
                            .SetVariant(UIButtonVariant.Outline)
                            .SetIcon(DemoIcons.Outline(DemoIcons.Region))
                            .SetTitle("Card · Top")
                            .SetTooltipTitle("Night Relay")
                            .SetTooltipImage(DemoImages.NightStreet)
                            .SetTooltipImagePlacement(UITooltipImagePlacement.Top)
                            .SetTooltip("Centered 64 × 64 px square above centered heading and summary."),
                        new ButtonComponent("card-tooltip-title")
                            .SetVariant(UIButtonVariant.Ghost)
                            .SetTitle("Heading + body")
                            .SetTooltipTitle("Scheduled window")
                            .SetTooltip("Starts at **02:00 UTC** across secondary replicas.")
                    ).SetWrap(true)
                ),
                DemoUI.CreateDarkIsland(UILayout.Row(8,
                    new ButtonComponent().SetVariant(UIButtonVariant.Primary).SetIcon(DemoIcons.Outline(DemoIcons.Upload)).SetTitle("Dark Primary"),
                    new ButtonComponent().SetVariant(UIButtonVariant.Outline).SetTitle("Dark Outline"),
                    new ButtonComponent().SetVariant(UIButtonVariant.Ghost).SetTitle("Dark Ghost"),
                    new ButtonComponent().SetVariant(UIButtonVariant.Danger).SetTitle("Dark Danger"),
                    new ButtonComponent().SetVariant(UIButtonVariant.Ghost).SetPressed(true).SetTitle("Dark Pressed")
                ).SetWrap(true))
            ),
            columns: 24
        );
}
