using System.Collections.Generic;
using DemoApp.Controllers.Base;
using DemoApp.Controllers.Layouts.Accordion;
using DemoApp.Views.Base;

namespace DemoApp.Views.Layouts.Accordion;

/// <summary>
/// One accordion and every property that can be bound to it; then the jobs it is given: a thing's facts one at a time, sections
/// whose headers say what is inside, and a task set up in steps.
/// </summary>
/// <remarks>
/// The sections are expanders, each with its own page; what the accordion adds is the rule that opening one closes the others, kept on
/// the page, and the shared edges that make them one block.
/// </remarks>
internal sealed class AccordionView : DemoComponentView, IUIViewDefinition
{
    private const string MainGroup = nameof(DemoStandardController.MainGroup);
    private const string AccordionGroup = nameof(AccordionController.AccordionGroup);
    private const string BorderGroup = nameof(AccordionController.BorderGroup);
    private const string StepsGroup = nameof(AccordionController.StepsGroup);

    public static string ViewKey => "demo.layouts.accordion";

    protected override string ComponentRoute => "/layouts/accordion";
    protected override string Header => "demo.layouts.accordion.header";
    protected override string HeaderDescription => "demo.layouts.accordion.description";

    protected override ContainerComponent CreatePreview()
        => DemoUI.CreatePreview(frame => frame.AddChild(new AccordionComponent()
            .BindStandard()
            .BindPadding<AccordionController>(static x => x.AccordionGroup.Padding)
            .BindBackground<AccordionController>(static x => x.AccordionGroup.Background)
            .BindOverflow<AccordionController>(static x => x.AccordionGroup.Overflow)
            .BindBorder(BorderGroup)
            // Set rather than bound: the sections are what the accordion holds, not something about it.
            .AddChild(new ExpanderComponent()
                .SetExpanded(true)
                .ConfigureDefaultHeader(header => header.SetTitle("Network"))
                .SetContent(new ParagraphComponent()
                    .SetDescription("A public address in eu-west and a private one on the customer's network; 1 Gbit/s, 5 TB of traffic a month included.")
                    .SetDescriptionType(UITextAppearance.Body)
                    .SetWrapMode(UITextWrapMode.Wrap)
                )
            )
            .AddChild(new ExpanderComponent()
                .SetExpanded(false)
                .ConfigureDefaultHeader(header => header.SetTitle("Firewall"))
                .SetContent(new ParagraphComponent()
                    .SetDescription("Four rules: HTTPS from anywhere, SSH from the office only, the database port from the API servers, nothing else in.")
                    .SetDescriptionType(UITextAppearance.Body)
                    .SetWrapMode(UITextWrapMode.Wrap)
                )
            )
            .AddChild(new ExpanderComponent()
                .SetExpanded(false)
                .ConfigureDefaultHeader(header => header.SetTitle("Monitoring"))
                .SetContent(new ParagraphComponent()
                    .SetDescription("A health check every 30 seconds; three failures in a row page whoever is on call.")
                    .SetDescriptionType(UITextAppearance.Body)
                    .SetWrapMode(UITextWrapMode.Wrap)
                )
            )
            .SetPlacement(1, 1, 24, 1)
        ), contentMinHeight: 300, framed: false);

    protected override ContainerComponent CreateOptions()
        => DemoUI.CreateOptions(
            DemoUI.CreateOptionSection(MainGroup, "Standard"),
            DemoUI.CreateOptionSection(AccordionGroup, "Accordion"),
            DemoUI.CreateOptionSection(BorderGroup, "Border")
        );

    // The two read-only ones side by side; the steps across the page, with their line under them.
    protected override IVisualComponent[] CreateExamples()
        => [.. DemoUI.CreateColumns([CreateOneOpenGroup()], [CreateSummaryGroup()]), CreateStepsGroup()];

    protected override IReadOnlyList<DemoComponentTab> CreateExtraTabs()
        => [new DemoComponentTab("styles", "demo.tab.styles", [CreateDarkAccordionMatrixGroup()])];

    /// <summary>
    /// The plain case: a server's facts, each a section, the one being read open and the rest closed by it.
    /// </summary>
    private static ContainerComponent CreateOneOpenGroup()
    {
        return DemoUI.CreateExample("One open at a time",
            new AccordionComponent()
                .AddChild(new ExpanderComponent()
                    .SetExpanded(true)
                    .ConfigureDefaultHeader(header => header.SetTitle("Disk"))
                    .SetContent(new ParagraphComponent()
                        .SetDescription("80 GB on the Standard plan, replicated once within the region.")
                        .SetDescriptionType(UITextAppearance.Body)
                        .SetDescriptionColor(UIThemeColor.Muted)
                    )
                )
                .AddChild(new ExpanderComponent()
                    .SetExpanded(false)
                    .ConfigureDefaultHeader(header => header.SetTitle("Plan"))
                    .SetContent(new ParagraphComponent()
                        .SetDescription("Standard: 2 vCPU and 4 GB of memory, €18 a month for each seat.")
                        .SetDescriptionType(UITextAppearance.Body)
                        .SetDescriptionColor(UIThemeColor.Muted)
                    )
                )
                .AddChild(new ExpanderComponent()
                    .SetExpanded(false)
                    .ConfigureDefaultHeader(header => header.SetTitle("Snapshots"))
                    .SetContent(new ParagraphComponent()
                        .SetDescription("Kept for 30 days; restoring one over a running server needs an admin.")
                        .SetDescriptionType(UITextAppearance.Body)
                        .SetDescriptionColor(UIThemeColor.Muted)
                    )
                ),
            note: "Opening one section closes its sibling client-side with zero round trips; clicking the open header collapses all."
        );
    }

    /// <summary>
    /// Headers that carry a line and a badge, so a closed section still says what is in it and which one needs reading.
    /// </summary>
    private static ContainerComponent CreateSummaryGroup()
    {
        return DemoUI.CreateExample("Headers that say what is inside",
            new AccordionComponent()
                .AddChild(new ExpanderComponent()
                    .SetExpanded(true)
                    .ConfigureDefaultHeader(header => header
                        .SetIcon(DemoIcons.Outline(DemoIcons.FileText))
                        .SetTitle("Billing")
                        .SetDescription("The September invoice is 14 days overdue")
                        .SetBadgeTitle("Past due")
                        .SetBadgeVariant(UIBadgeVariant.Warning)
                    )
                    .SetContent(UIDetails.List(("Invoice", "September, SUB-000003"), ("Amount", "€464.64 with VAT"), ("Reminder", "Sent on 8 October")))
                )
                .AddChild(new ExpanderComponent()
                    .SetExpanded(false)
                    .ConfigureDefaultHeader(header => header
                        .SetIcon(DemoIcons.Outline(DemoIcons.Server))
                        .SetTitle("Servers")
                        .SetDescription("Pro, all in eu-west")
                        .SetBadgeTitle("6 running")
                        .SetBadgeVariant(UIBadgeVariant.Success)
                    )
                    .SetContent(UIDetails.List(("api", "2 servers"), ("web", "2 servers"), ("db", "2 servers")))
                )
                .AddChild(new ExpanderComponent()
                    .SetExpanded(false)
                    .ConfigureDefaultHeader(header => header
                        .SetIcon(DemoIcons.Outline(DemoIcons.Groups))
                        .SetTitle("Access")
                        .SetDescription("Who at the customer may sign in")
                        .SetBadgeTitle("3 people")
                        .SetBadgeVariant(UIBadgeVariant.Surface)
                    )
                    .SetContent(UIDetails.List(("Owner", "ops@bramble.example"), ("Billing", "accounts@bramble.example"), ("Viewer", "studio@bramble.example")))
                ),
            note: "Summary subtitles and status badges surface key state while sections remain collapsed."
        );
    }

    /// <summary>
    /// A task set up in steps: each section's <c>Expanded</c> is bound, Next opens the following one from the controller, and a header
    /// pressed to go back writes its section back.
    /// </summary>
    private static ContainerComponent CreateStepsGroup()
    {
        return DemoUI.CreateExample("Multi-step release wizard",
            UILayout.Columns(24,
                new AccordionComponent()
                    .AddChild(new ExpanderComponent()
                        .BindExpanded<ReleaseStepsGroupContext>(static x => x.ImageOpen, UIBindingScope.Relative)
                        .ConfigureDefaultHeader(header => header
                            .SetTitle("1 · Image")
                            .BindDescription<ReleaseStepsGroupContext>(static x => x.ImageSummary, UIBindingScope.Relative)
                        )
                        .SetContent(UILayout.Stack(12)
                            .AddChild(new SelectComponent()
                                .SetTitle("Image")
                                .SetOptions(
                                [
                                    new OptionItem { Id = "billing:2.5.0", Title = "billing:2.5.0 · built today" },
                                    new OptionItem { Id = "billing:2.4.1", Title = "billing:2.4.1 · running now" }
                                ])
                                .BindValue<ReleaseStepsGroupContext>(static x => x.SelectedImage, UIBindingScope.Relative)
                                .OnChange(nameof(AccordionController.SyncWizardSelection))
                            )
                            .AddChild(new ButtonComponent()
                                .OnClick(nameof(AccordionController.OpenRegions))
                                .SetVariant(UIButtonVariant.Primary)
                                .SetSize(UISize.Small)
                                .SetHorizontalAlignment(UIAlignment.Start)
                                .SetTitle("Next")
                            )
                        )
                    )
                    .AddChild(new ExpanderComponent()
                        .BindExpanded<ReleaseStepsGroupContext>(static x => x.RegionsOpen, UIBindingScope.Relative)
                        .ConfigureDefaultHeader(header => header
                            .SetTitle("2 · Regions")
                            .BindDescription<ReleaseStepsGroupContext>(static x => x.RegionsSummary, UIBindingScope.Relative)
                        )
                        .SetContent(UILayout.Stack(12)
                            .AddChild(new CheckboxComponent()
                                .SetTitle("Europe West")
                                .BindValue<ReleaseStepsGroupContext>(static x => x.EuWest, UIBindingScope.Relative)
                                .OnChange(nameof(AccordionController.SyncWizardSelection))
                            )
                            .AddChild(new CheckboxComponent()
                                .SetTitle("Europe Central")
                                .BindValue<ReleaseStepsGroupContext>(static x => x.EuCentral, UIBindingScope.Relative)
                                .OnChange(nameof(AccordionController.SyncWizardSelection))
                            )
                            .AddChild(new CheckboxComponent()
                                .SetTitle("US East")
                                .BindValue<ReleaseStepsGroupContext>(static x => x.UsEast, UIBindingScope.Relative)
                                .OnChange(nameof(AccordionController.SyncWizardSelection))
                            )
                            .AddChild(new CheckboxComponent()
                                .SetTitle("Europe North")
                                .BindValue<ReleaseStepsGroupContext>(static x => x.EuNorth, UIBindingScope.Relative)
                                .OnChange(nameof(AccordionController.SyncWizardSelection))
                            )
                            .AddChild(new CheckboxComponent()
                                .SetTitle("Asia South")
                                .BindValue<ReleaseStepsGroupContext>(static x => x.ApSouth, UIBindingScope.Relative)
                                .OnChange(nameof(AccordionController.SyncWizardSelection))
                            )
                            .AddChild(new ButtonComponent()
                                .OnClick(nameof(AccordionController.OpenWindow))
                                .BindEnabled<ReleaseStepsGroupContext>(static x => x.HasSelectedRegion, UIBindingScope.Relative)
                                .SetVariant(UIButtonVariant.Primary)
                                .SetSize(UISize.Small)
                                .SetHorizontalAlignment(UIAlignment.Start)
                                .SetTitle("Next")
                            )
                        )
                    )
                    .AddChild(new ExpanderComponent()
                        .BindExpanded<ReleaseStepsGroupContext>(static x => x.WindowOpen, UIBindingScope.Relative)
                        .ConfigureDefaultHeader(header => header
                            .SetTitle("3 · Window")
                            .BindDescription<ReleaseStepsGroupContext>(static x => x.WindowSummary, UIBindingScope.Relative)
                        )
                        .SetContent(UILayout.Stack(12)
                            .AddChild(new SelectComponent()
                                .SetTitle("Release window")
                                .SetOptions(
                                [
                                    new OptionItem { Id = "tonight", Title = "Tonight, 02:00–04:00 UTC" },
                                    new OptionItem { Id = "saturday", Title = "Saturday, 02:00–04:00 UTC" }
                                ])
                                .BindValue<ReleaseStepsGroupContext>(static x => x.SelectedWindow, UIBindingScope.Relative)
                                .OnChange(nameof(AccordionController.SyncWizardSelection))
                            )
                            .AddChild(new ButtonComponent()
                                .OnClick(nameof(AccordionController.ScheduleRelease))
                                .BindEnabled<ReleaseStepsGroupContext>(static x => x.HasSelectedRegion, UIBindingScope.Relative)
                                .SetVariant(UIButtonVariant.Primary)
                                .SetSize(UISize.Small)
                                .SetHorizontalAlignment(UIAlignment.Start)
                                .SetTitle("Schedule the release")
                            )
                        )
                    ),
                new CardComponent()
                    .SetSurface(UISurfaceStyle.Surface)
                    .SetVerticalAlignment(UIAlignment.Start)
                    .ConfigureDefaultHeader(header => header
                        .SetIcon(DemoIcons.Outline(DemoIcons.Upload))
                        .SetTitle("Live release summary")
                        .SetDescription("Updates as each accordion step changes")
                    )
                    .SetContent(UILayout.Stack(12,
                        new TextComponent()
                            .SetTitle("Image")
                            .SetTitleType(UITextAppearance.Overline)
                            .SetTitleColor(UIThemeColor.Muted)
                            .BindDescription<ReleaseStepsGroupContext>(static x => x.ImageSummary, UIBindingScope.Relative)
                            .SetDescriptionType(UITextAppearance.Body),
                        new TextComponent()
                            .SetTitle("Target regions")
                            .SetTitleType(UITextAppearance.Overline)
                            .SetTitleColor(UIThemeColor.Muted)
                            .BindDescription<ReleaseStepsGroupContext>(static x => x.RegionsSummary, UIBindingScope.Relative)
                            .SetDescriptionType(UITextAppearance.Body),
                        new TextComponent()
                            .SetTitle("Maintenance window")
                            .SetTitleType(UITextAppearance.Overline)
                            .SetTitleColor(UIThemeColor.Muted)
                            .BindDescription<ReleaseStepsGroupContext>(static x => x.WindowSummary, UIBindingScope.Relative)
                            .SetDescriptionType(UITextAppearance.Body)
                    ))
            ),
            columns: 24,
            note: "Two-way `Expanded` and form bindings update headers and the summary live; unchecking all regions disables advancing.",
            context: StepsGroup
        );
    }

    private static ContainerComponent CreateDarkAccordionMatrixGroup()
        => DemoUI.CreateExample("Bordered surface vs Dark-theme accordion",
            UILayout.Columns(16,
                new AccordionComponent()
                    .SetBackground(UIThemeColor.FromStyle(UIColorStyle.Surface))
                    .AddChild(new ExpanderComponent()
                        .SetExpanded(true)
                        .ConfigureDefaultHeader(header => header
                            .SetIcon(DemoIcons.Outline(DemoIcons.Shield))
                            .SetTitle("Ingress TLS")
                            .SetBadgeTitle("Strict")
                            .SetBadgeVariant(UIBadgeVariant.Success)
                        )
                        .SetContent(UIText.Caption("TLS 1.3 minimum", "HSTS max-age 1 year"))
                    )
                    .AddChild(new ExpanderComponent()
                        .SetExpanded(false)
                        .ConfigureDefaultHeader(header => header
                            .SetIcon(DemoIcons.Outline(DemoIcons.Server))
                            .SetTitle("Egress NAT")
                            .SetBadgeTitle("2 static IPs")
                            .SetBadgeVariant(UIBadgeVariant.Surface)
                        )
                        .SetContent(UIText.Caption("eu-west-1a & 1b", "Allowlisted by partner webhooks"))
                    ),
                DemoUI.CreateDarkIsland(new AccordionComponent()
                    .AddChild(new ExpanderComponent()
                        .SetExpanded(true)
                        .ConfigureDefaultHeader(header => header
                            .SetTitle("Dark · Compute quota")
                            .SetDescription("32 of 64 vCPU allocated")
                        )
                        .SetContent(UIText.Caption("Standard & Pro pools", "Auto-scales up to 64 vCPU"))
                    )
                    .AddChild(new ExpanderComponent()
                        .SetExpanded(false)
                        .ConfigureDefaultHeader(header => header
                            .SetTitle("Dark · Object storage")
                            .SetDescription("1.4 TB across 3 buckets")
                        )
                        .SetContent(UIText.Caption("Snapshots & build artifacts", "Lifecycle rule: 30 days"))
                    )
                )
            ),
            columns: 24
        );
}
