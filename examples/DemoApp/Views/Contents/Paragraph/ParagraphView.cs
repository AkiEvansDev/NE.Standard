using System.Collections.Generic;
using System.Linq;
using DemoApp.Controllers.Base;
using DemoApp.Controllers.Contents.Paragraph;
using DemoApp.Views.Base;

namespace DemoApp.Views.Contents.Paragraph;

/// <summary>
/// One paragraph and every property that can be bound to it — the text page's surface, plus wrapping; then what a paragraph does
/// that text content does not: run.
/// </summary>
/// <remarks>Which of the two components a piece of writing belongs in, what a clamp is for, and the inline markup.</remarks>
internal sealed class ParagraphView : DemoComponentView, IUIViewDefinition
{
    private const string MainGroup = nameof(DemoStandardController.MainGroup);
    private const string ContentGroup = nameof(ParagraphController.ContentGroup);
    private const string LayoutGroup = nameof(ParagraphController.LayoutGroup);
    private const string BadgeGroup = nameof(ParagraphController.BadgeGroup);

    private const string LongMarkup = "A longer supporting description, with **emphasis** and [a link](/screens/article) in it, long enough to wrap across several lines of a narrow column.";
    private const string LongTitle = "A title long enough to need a second line of its own";

    private static readonly (string Title, string Body)[] FeedEntries =
    [
        ("Provisioner 2.4", "**One-minute servers in Europe North**, a rewritten disk allocator and forty-one fixes. The rollout pauses itself if the error rate doubles in any region, and the thresholds are in [the rollout plan](/screens/notes)."),
        ("Provisioner 2.3", "Resizing between plans without a restart, and a snapshot before each."),
        ("Provisioner 2.2", "Server images moved into object storage in every region, which is why a new server now starts from a copy kept next to it instead of one fetched from Europe West — only the first server of an image in a region still waits for it.")
    ];

    public static string ViewKey => "demo.contents.paragraph";

    protected override string ComponentRoute => "/contents/paragraph";
    protected override string Header => "demo.contents.paragraph.header";
    protected override string HeaderDescription => "demo.contents.paragraph.description";
    protected override (string Route, string Title)? ComposedIn => ("/screens/article", "demo.nav.screens.article");

    protected override ContainerComponent CreatePreview()
        => DemoUI.CreatePreview(frame => frame.AddChild(Bind(new ParagraphComponent()).SetPlacement(1, 1, 24, 1)));

    private static ParagraphComponent Bind(ParagraphComponent paragraph)
        => paragraph
            .BindStandard()
            .BindTextContent(ContentGroup)
            .BindDescription<ParagraphController>(static x => x.ContentGroup.Description)
            .BindDescriptionType<ParagraphController>(static x => x.ContentGroup.DescriptionType)
            .BindDescriptionColor<ParagraphController>(static x => x.ContentGroup.DescriptionColor)
            .BindTextAlignment<ParagraphController>(static x => x.LayoutGroup.TextAlignment)
            .BindWrapMode<ParagraphController>(static x => x.LayoutGroup.WrapMode)
            .BindMaxLines<ParagraphController>(static x => x.LayoutGroup.MaxLines)
            .BindShowQuoteLine<ParagraphController>(static x => x.LayoutGroup.ShowQuoteLine)
            .BindQuoteLineColor<ParagraphController>(static x => x.LayoutGroup.QuoteLineColor)
            .BindTextSelectable<ParagraphController>(static x => x.LayoutGroup.TextSelectable)
            .BindBadgePlacement<ParagraphController>(static x => x.BadgeGroup.BadgePlacement)
            .BindBadgeVariant<ParagraphController>(static x => x.BadgeGroup.BadgeVariant)
            .BindBadgeColor<ParagraphController>(static x => x.BadgeGroup.BadgeColor)
            .BindBadgeFill<ParagraphController>(static x => x.BadgeGroup.BadgeFill)
            .BindBadgeIcon<ParagraphController>(static x => x.BadgeGroup.BadgeIcon)
            .BindBadgeIconColor<ParagraphController>(static x => x.BadgeGroup.BadgeIconColor)
            .BindBadgeIconSize<ParagraphController>(static x => x.BadgeGroup.BadgeIconSize)
            .BindBadgeTitle<ParagraphController>(static x => x.BadgeGroup.BadgeTitle)
            .BindBadgeTitleType<ParagraphController>(static x => x.BadgeGroup.BadgeTitleType)
            .BindBadgeTooltip<ParagraphController>(static x => x.BadgeGroup.BadgeTooltip)
            .BindBadgeTooltipPlacement<ParagraphController>(static x => x.BadgeGroup.BadgeTooltipPlacement);

    protected override ContainerComponent CreateOptions()
        => DemoUI.CreateOptions(
            DemoUI.CreateOptionSection(MainGroup, "Standard"),
            DemoUI.CreateOptionSection(LayoutGroup, "Layout"),
            DemoUI.CreateOptionSection(ContentGroup, "Content"),
            DemoUI.CreateOptionSection(BadgeGroup, "Badge")
        );

    protected override IVisualComponent[] CreateExamples()
        => [CreateUsesGroup(), CreateQuoteGroup(), CreateClampGroup(), CreateMarkupGroup()];

    protected override IReadOnlyList<DemoComponentTab> CreateExtraTabs()
        => [new DemoComponentTab("styles", "demo.tab.styles", [CreateFieldNoteAndDarkMatrixGroup()])];

    /// <summary>
    /// The jobs a paragraph is given — a notice above a form, an empty state, a note beside a setting, a release entry — and the same
    /// words in text content beside it.
    /// </summary>
    /// <remarks>
    /// The pair is what the split is about: only the description wraps, and only text content centres its glyph and badge. The four
    /// stand two to a row, each half the group: a fixed width each left a fourth alone on a row of its own.
    /// </remarks>
    private static ContainerComponent CreateUsesGroup()
    {
        return DemoUI.CreateExample("Multi-line prose vs single-line TextComponent",
            UILayout.Stack(16,
                // Each one inside the ground it actually has, or four blocks of loose prose read as a rendering fault.
                UILayout.Columns(16,
                    new SurfaceComponent()
                        .SetSurface(UISurfaceStyle.Tinted)
                        .SetBackground(UIThemeColor.FromStyle(UIColorStyle.Danger))
                        .SetContent(new ParagraphComponent()
                            .SetIcon(DemoIcons.Alert)
                            .SetIconColor(UIThemeColor.FromStyle(UIColorStyle.Danger))
                            .SetTitle("Environment locked")
                            .SetTitleColor(UIThemeColor.FromStyle(UIColorStyle.Danger))
                            .SetDescription("Changes are applied through [change requests](/screens/notes). Ask an **owner** to unlock it if you need to edit anything here directly.")
                            // The sentence keeps its own colour: Muted under a Danger title falls below contrast.
                            .SetDescriptionColor(UIThemeColor.FromStyle(UIColorStyle.OnSurface))
                        ),
                    new SurfaceComponent()
                        .SetSurface(UISurfaceStyle.Background)
                        .SetContent(new ParagraphComponent()
                            .SetIcon(DemoIcons.Search)
                            .SetIconColor(UIThemeColor.Muted)
                            .SetTitle("No servers matched")
                            .SetDescription("Try a shorter query, or clear the *region* filter — servers stopped for **thirty days** are archived and hidden by default. [Show archived servers](/screens/admin)")
                            .SetDescriptionColor(UIThemeColor.Muted)
                        )
                ),
                UILayout.Columns(16,
                    new SurfaceComponent()
                        .SetSurface(UISurfaceStyle.Surface)
                        .SetContent(new ParagraphComponent()
                            .SetTitle("Daily backups")
                            .SetBadgeTitle("Recommended")
                            .SetBadgeVariant(UIBadgeVariant.Success)
                            .SetDescription("Every server in the account is backed up **once a day**, and each backup is kept for 30 days. Turning this off leaves backups already taken alone — see [the backup policy](/screens/settings).")
                            .SetDescriptionColor(UIThemeColor.Muted)
                        ),
                    new SurfaceComponent()
                        .SetSurface(UISurfaceStyle.Surface)
                        .SetContent(new ParagraphComponent()
                            .SetIcon(DemoIcons.FileText)
                            .SetTitle("Provisioner 2.4")
                            .SetTitleType(UITextAppearance.Subtitle)
                            .SetBadgeTitle("12 Aug")
                            .SetBadgeVariant(UIBadgeVariant.Info)
                            .SetDescription("**One-minute servers in Europe North**, a rewritten disk allocator and forty-one fixes. The rollout pauses itself if the error rate doubles in any region — [full changelog](/screens/article).")
                        )
                ),
                // A narrow width on each, in its own half: the point is how each answers a column too narrow for the words.
                UILayout.Columns(16,
                    DemoUI.CreateLabelled("The same words as text content", new TextComponent()
                        .SetIcon(DemoIcons.FileText)
                        .SetTitle(LongTitle)
                        .SetDescription(LongMarkup)
                        .SetBadgeTitle("New")
                        .SetBadgeVariant(UIBadgeVariant.Success)
                        .SetMaxWidth(UILayoutLength.Absolute(290))
                    ),
                    DemoUI.CreateLabelled("As a paragraph", new ParagraphComponent()
                        .SetIcon(DemoIcons.FileText)
                        .SetTitle(LongTitle)
                        .SetDescription(LongMarkup)
                        .SetBadgeTitle("New")
                        .SetBadgeVariant(UIBadgeVariant.Success)
                        .SetMaxWidth(UILayoutLength.Absolute(290))
                    )
                )
            ),
            columns: 24,
            note: "The last pair is one body in both components: only the paragraph's description runs on, and only text content centres the glyph and the badge on the block."
        );
    }

    /// <summary>
    /// A line beside the description sets it off as a quotation or a note; on a surface it makes a block.
    /// </summary>
    private static ContainerComponent CreateQuoteGroup()
    {
        return DemoUI.CreateExample("Quote & callout accent line (ShowQuoteLine)",
            UILayout.Columns(16,
                new SurfaceComponent()
                    .SetSurface(UISurfaceStyle.Background)
                    .SetContent(new ParagraphComponent()
                        .SetTitle("From the incident review")
                        .SetTitleType(UITextAppearance.Subtitle)
                        .SetShowQuoteLine(true)
                        .SetDescription("The rollout paused itself at four percent, which is the number we had argued about for a week and never written down. It was right.")
                        .SetDescriptionColor(UIThemeColor.Muted)
                    ),
                new SurfaceComponent()
                    .SetSurface(UISurfaceStyle.Surface)
                    .SetContent(new ParagraphComponent()
                        .SetShowQuoteLine(true)
                        .SetQuoteLineColor(UIThemeColor.FromStyle(UIColorStyle.Primary))
                        .SetDescription("A note with no title of its own: the line is what says it stands apart from the prose around it.")
                    ),
                new SurfaceComponent()
                    .SetSurface(UISurfaceStyle.Tinted)
                    .SetBackground(UIThemeColor.FromStyle(UIColorStyle.Warning))
                    .SetContent(new ParagraphComponent()
                        .SetTitle("Before you continue")
                        .SetTitleColor(UIThemeColor.FromStyle(UIColorStyle.Warning))
                        .SetShowQuoteLine(true)
                        .SetQuoteLineColor(UIThemeColor.FromStyle(UIColorStyle.Warning))
                        .SetDescription("Deploys to this environment are **frozen** until Monday. The freeze lifts on its own; nobody has to be asked.")
                        .SetDescriptionColor(UIThemeColor.FromStyle(UIColorStyle.OnSurface))
                    )
            ),
            columns: 24
        );
    }

    /// <summary>
    /// What a clamp is for: in a list, one entry with more to say must not push the next one off the screen.
    /// </summary>
    /// <remarks>The two lists in halves of the group, each the width of a feed's column, so the clamp has a column to bite in.</remarks>
    private static ContainerComponent CreateClampGroup()
    {
        return DemoUI.CreateExample("Line clamping (SetMaxLines)",
            UILayout.Columns(16,
                DemoUI.CreateLabelled("Unclamped", UILayout.Stack(10)
                    .SetMaxWidth(UILayoutLength.Absolute(360))
                    .AddChildren(FeedEntries.Select(entry => new ParagraphComponent()
                        .SetIcon(DemoIcons.FileText)
                        .SetTitle(entry.Title)
                        .SetTitleType(UITextAppearance.Subtitle)
                        .SetDescription(entry.Body)
                        .SetDescriptionColor(UIThemeColor.Muted)
                    ))
                ),
                DemoUI.CreateLabelled("Two lines each", UILayout.Stack(10)
                    .SetMaxWidth(UILayoutLength.Absolute(360))
                    .AddChildren(FeedEntries.Select(entry => new ParagraphComponent()
                        .SetIcon(DemoIcons.FileText)
                        .SetTitle(entry.Title)
                        .SetTitleType(UITextAppearance.Subtitle)
                        .SetDescription(entry.Body)
                        .SetDescriptionColor(UIThemeColor.Muted)
                        // MaxLines clamps the wrapping description, an ellipsis on its last line.
                        .SetMaxLines(2)
                    ))
                )
            ),
            columns: 24
        );
    }

    /// <summary>
    /// The inline markup surviving a line break and a clamp; one sample is prose that only looks like markup.
    /// </summary>
    private static ContainerComponent CreateMarkupGroup()
    {
        return DemoUI.CreateExample("Inline markup",
            // Two columns rather than one: seven samples in one column is half a page of prose.
            UILayout.Columns(32,
                UILayout.Stack(24,
                    new ParagraphComponent()
                        .SetTitle("A link that falls across a line break")
                        .SetDescription("The rollout pauses itself if the error rate doubles in any region — the thresholds, and who is paged when one is crossed, are in [the rollout plan](/screens/notes)."),
                    new ParagraphComponent()
                        .SetTitle("Emphasis inside a sentence")
                        .SetDescription("**Provisioner 2.4** ships *incremental* resizing. The old __stop and copy__ path still works and is ~~supported~~ scheduled for removal in 2.6."),
                    new ParagraphComponent()
                        .SetTitle("Prose that only looks like markup")
                        .SetDescription(@"Retries are computed as 3 * 4 per region, written to deploy_log_eu and spaced ~ 2 minutes apart, and a \* on its own is just an asterisk."),
                    new ParagraphComponent()
                        .SetTitle("Clamped, with markup in the cut part")
                        .SetDescription("**Provisioner 2.4** ships one-minute servers in Europe North, a rewritten disk allocator and forty-one fixes, of which [nine](/screens/article) were reported by customers; the rollout pauses itself if the error rate doubles in any region.")
                        .SetMaxLines(2)
                ),
                UILayout.Stack(24,
                    new ParagraphComponent()
                        .SetTitle("A name that is a name, not prose")
                        .SetDescription("`provision.sh` runs on a new server's first boot, so a typo in it fails the provisioning run. The plan is read from `server.json`, and a code run is the one that does not nest — `**this**` stays as typed."),
                    // Built from the constants: a name spelt by hand would be a mark that silently never draws.
                    new ParagraphComponent()
                        .SetTitle("A mark standing in the sentence")
                        .SetDescription($"A tick ![{DemoIcons.Check}] means every gate answered, a clock ![{DemoIcons.Clock}] means one has not answered yet, "
                            + $"and a warning ![{DemoIcons.Alert}] means one answered no. A mark is not a word, and it is not read aloud with them: "
                            + @"!\[the bracket escaped] reads as the text it is."
                        ),
                    // A fold's text is markup of its own, folds included; nothing about it reaches the server.
                    new ParagraphComponent()
                        .SetTitle("A run the reader unfolds")
                        .SetDescription("Deploys to this environment are **frozen** until Monday. [Why?]{Europe North is being moved onto new disks after the provisioner "
                            + "rewrite, and the freeze lifts on its own. [What moving means]{Every server is snapshotted and restored onto the new disks by "
                            + "[the provisioner](/screens/admin); nobody has to do anything by hand.} Ask an **owner** if something "
                            + "cannot wait.} Nothing else changes for you."
                        )
                )
            ),
            columns: 24
        );
    }

    private static ContainerComponent CreateFieldNoteAndDarkMatrixGroup()
        => DemoUI.CreateExample("Field notes (SetFieldNote) & Dark-theme callout lines",
            UILayout.Columns(16,
                UILayout.Stack(6,
                    new TextInputComponent()
                        .SetAppearance(UIInputAppearance.Outline)
                        .SetTitle("Webhook signing secret")
                        .SetValue("whsec_9a82c4e0f12b"),
                    new ParagraphComponent()
                        .SetFieldNote(true)
                        .SetDescription("Sent in the `X-Orvane-Signature` header on every delivery — see [webhook docs](/screens/article).")
                        .SetDescriptionType(UITextAppearance.Caption)
                        .SetDescriptionColor(UIThemeColor.Muted)
                ),
                new SurfaceComponent()
                    .SetTheme(UIThemeMode.Dark)
                    .SetSurface(UISurfaceStyle.Background)
                    .SetPadding(UIThickness.Uniform(16))
                    .SetContent(UILayout.Stack(12,
                        new ParagraphComponent()
                            .SetShowQuoteLine(true)
                            .SetQuoteLineColor(UIThemeColor.FromStyle(UIColorStyle.Info))
                            .SetTitle("Info quote line on dark")
                            .SetTitleType(UITextAppearance.Subtitle)
                            .SetDescription("Zero-downtime livepatch is active across **eu-west** and **us-east**."),
                        new ParagraphComponent()
                            .SetShowQuoteLine(true)
                            .SetQuoteLineColor(UIThemeColor.FromStyle(UIColorStyle.Success))
                            .SetDescription("All 12 replicas passed post-deploy readiness checks.")
                    ))
            ),
            columns: 24,
            note: "`SetFieldNote(true)` aligns a helper paragraph's horizontal inset and spacing with the input field above it (`UIForm.Field` sets it automatically)."
        );
}
