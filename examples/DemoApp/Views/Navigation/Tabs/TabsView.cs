using System.Collections.Generic;
using DemoApp.Controllers.Base;
using DemoApp.Controllers.Navigation.Tabs;
using DemoApp.Views.Base;

namespace DemoApp.Views.Navigation.Tabs;

/// <summary>
/// One strip over three fixed pages and every property that can be bound to it; then where a strip of fixed pages is written: a
/// settings page, and an inbox whose caption counts.
/// </summary>
/// <remarks>
/// <c>SelectedKey</c> is two-way; <c>SelectionStyle</c> is the strip's other row, and everything past those two belongs to a caption.
/// Nothing is re-rendered on a switch, so a page keeps what was typed while another is showing. A strip inside a card is on the
/// card's page.
/// </remarks>
internal sealed class TabsView : DemoComponentView, IUIViewDefinition
{
    private const string MainGroup = nameof(DemoStandardController.MainGroup);
    private const string TabsGroup = nameof(TabsController.TabsGroup);

    public static string ViewKey => "demo.navigation.tabs";

    protected override string ComponentRoute => "/navigation/tabs";
    protected override string Header => "demo.navigation.tabs.header";
    protected override string HeaderDescription => "demo.navigation.tabs.description";

    protected override ContainerComponent CreatePreview()
        => DemoUI.CreatePreview(frame => frame.AddChild(new TabsComponent()
            .BindStandard()
            .BindSelectedKey<TabsController>(static x => x.TabsGroup.SelectedKey)
            .BindSelectionStyle<TabsController>(static x => x.TabsGroup.SelectionStyle)
            .BindShowOverflow<TabsController>(static x => x.TabsGroup.ShowOverflow)
            .AddTab(TabsGroupContext.OverviewKey,
                new TabCaptionComponent()
                    .SetTitle("Overview")
                    .BindIcon<TabsController>(static x => x.TabsGroup.OverviewIcon),
                CreateOverviewPage()
            )
            .AddTab(TabsGroupContext.ActivityKey,
                new TabCaptionComponent()
                    .SetTitle("Activity")
                    .BindBadgeTitle<TabsController>(static x => x.TabsGroup.ActivityBadge),
                CreateActivityPage()
            )
            .AddTab(TabsGroupContext.DeploymentsKey, "Deployments", CreateNotePage("48 releases rolled out across eu-west and us-east in the last seven days."))
            .AddTab(TabsGroupContext.MetricsKey, "Metrics", CreateNotePage("p95 latency 18 ms · CPU 42 % · Memory 61 %."))
            .AddTab(TabsGroupContext.AlertsKey, "Alerts", CreateNotePage("No active paging alerts. Last resolved 12 days ago."))
            .AddTab(TabsGroupContext.SnapshotsKey, "Snapshots", CreateNotePage("Nightly volume snapshots retained for 30 days in object storage."))
            .AddTab(TabsGroupContext.AuditKey, "Audit log", CreateNotePage("Every configuration write signed and retained for 365 days."))
            .AddTab(TabsGroupContext.SettingsKey,
                new TabCaptionComponent()
                    .SetTitle("Settings")
                    .BindVisibility<TabsController>(static x => x.TabsGroup.SettingsVisible),
                CreateSettingsPage()
            )
            .SetPlacement(1, 1, 24, 1)
        ), contentMinHeight: 300);

    /// <summary>The facts of a deploy: what went out, where, and when.</summary>
    private static StackPanelComponent CreateOverviewPage()
        => TabsDemo.CreatePage()
            .AddChild(CreateReading("Environment", "production · eu-west"))
            .AddChild(CreateReading("Release", "#481 of billing"))
            .AddChild(CreateReading("Started", "Today at 12:04 by Robin Hale"))
            .AddChild(CreateReading("State", "Healthy — 12 of 12 replicas ready"));

    private static TextComponent CreateReading(string name, string value)
        => new TextComponent()
            .SetTitle(value)
            .SetDescription(name)
            .SetDescriptionType(UITextAppearance.Caption)
            .SetDescriptionColor(UIThemeColor.Muted);

    /// <summary>What happened, newest first; the page the badge counts for.</summary>
    private static StackPanelComponent CreateActivityPage()
        => TabsDemo.CreatePage()
            .AddChild(CreateEvent("12:31", "Replica 7 restarted after a failed readiness probe."))
            .AddChild(CreateEvent("12:19", "Traffic shifted to 100 %."))
            .AddChild(CreateEvent("12:04", "Rollout started from release #481."));

    private static TextComponent CreateEvent(string time, string text)
        => new TextComponent()
            .SetIcon(DemoIcons.Outline(DemoIcons.Clock))
            .SetTitle(text)
            .SetDescription(time)
            .SetDescriptionType(UITextAppearance.Caption)
            .SetDescriptionColor(UIThemeColor.Muted);

    private static StackPanelComponent CreateNotePage(string summary)
        => TabsDemo.CreatePage()
            .AddChild(new ParagraphComponent().SetDescription(summary).SetDescriptionType(UITextAppearance.Body));

    /// <summary>The knobs a deploy has: inputs, so the page holds state of its own across a switch.</summary>
    private static StackPanelComponent CreateSettingsPage()
        => TabsDemo.CreatePage()
            .AddChild(new SwitchComponent().SetTitle("Roll back on a failed probe").SetValue(true))
            .AddChild(new SwitchComponent().SetTitle("Notify the admin on call"))
            .AddChild(new TextInputComponent().SetTitle("Probe path").SetValue("/healthz"));

    protected override ContainerComponent CreateOptions()
        => DemoUI.CreateOptions(
            DemoUI.CreateOptionSection(MainGroup, "Standard"),
            DemoUI.CreateOptionSection(TabsGroup, "Tabs")
        );

    protected override IVisualComponent[] CreateExamples()
        // The comparison across the page, its two strips side by side, where at half the page it stood alone in its row.
        => [.. DemoUI.CreateColumns([CreateSettingsGroup(), CreateActionsGroup()], [CreateCountGroup(), CreateModeSwitchGroup()]), CreateAgainstViewGroup()];

    protected override IReadOnlyList<DemoComponentTab> CreateExtraTabs()
        => [new DemoComponentTab("styles", "demo.tab.styles", [CreateAddressAndSelectionMatrixGroup()])];

    /// <summary>
    /// A settings page too long for a column, cut into the three questions it asks.
    /// </summary>
    private static ContainerComponent CreateSettingsGroup()
    {
        return DemoUI.CreateExample("A settings page",
            new SurfaceComponent()
                .SetMaxWidth(UILayoutLength.Absolute(460))
                .SetContent(new TabsComponent()
                    // A profile's fields, outlined as a settings form's are.
                    .AddTab("profile", "Profile", UILayout.Stack(10)
                        .AddChild(new TextInputComponent().SetAppearance(UIInputAppearance.Outline).SetTitle("Display name").SetValue("Robin Hale"))
                        .AddChild(new TextInputComponent().SetAppearance(UIInputAppearance.Outline).SetTitle("Email").SetValue("robin@orvane.example"))
                    )
                    .AddTab("notifications", "Notifications", UILayout.Stack(10)
                        .AddChild(new SwitchComponent().SetTitle("A deploy finishes").SetValue(true))
                        .AddChild(new SwitchComponent().SetTitle("A deploy fails").SetValue(true))
                        .AddChild(new SwitchComponent().SetTitle("Someone mentions me"))
                    )
                    .AddTab("security", "Security", UILayout.Stack(10)
                        .AddChild(new SwitchComponent().SetTitle("Require a second factor").SetValue(true))
                        .AddChild(new TextComponent()
                            .SetIcon(DemoIcons.Outline(DemoIcons.Lock))
                            .SetTitle("Last signed in today at 09:12")
                            .SetDescription("A browser on a laptop · Amsterdam")
                            .SetDescriptionType(UITextAppearance.Caption)
                            .SetDescriptionColor(UIThemeColor.Muted)
                        )
                    )
                )
        );
    }

    /// <summary>
    /// Actions at the strip's end: a filter over every page (<c>AddAction</c>), a panel of its own opening from its button, and a new
    /// release that only the releases page offers (<c>AddTabAction</c>), shown with it on the page alone — sized to the captions, the
    /// captions keeping the room they leave.
    /// </summary>
    private static ContainerComponent CreateActionsGroup()
    {
        return DemoUI.CreateExample("Trailing tab-strip actions",
            new SurfaceComponent()
                .SetMaxWidth(UILayoutLength.Absolute(460))
                .SetContent(new TabsComponent()
                    .AddTab("deploys", "Deploys", UILayout.Stack(10)
                        .AddChild(new TextComponent().SetIcon(DemoIcons.Outline(DemoIcons.Upload)).SetTitle("billing #482 to production").SetDescription("Today at 09:41 · Sam Ortega").SetDescriptionType(UITextAppearance.Caption).SetDescriptionColor(UIThemeColor.Muted))
                        .AddChild(new TextComponent().SetIcon(DemoIcons.Outline(DemoIcons.Upload)).SetTitle("search #120 to staging").SetDescription("Yesterday at 17:05 · Priya Nair").SetDescriptionType(UITextAppearance.Caption).SetDescriptionColor(UIThemeColor.Muted))
                    )
                    .AddTab("releases", "Releases", UILayout.Stack(10)
                        .AddChild(new TextComponent().SetTitle("Release 483").SetDescription("Planned for Thursday").SetDescriptionType(UITextAppearance.Caption).SetDescriptionColor(UIThemeColor.Muted))
                    )
                    .AddTabAction("releases", UIIconButtons.New().SetTooltip("New release"))
                    .AddAction(new FlyoutComponent()
                        .SetPopupPlacement(UIPopupPlacement.BottomEnd)
                        .SetAnchor(UIIconButtons.Filter())
                        // A width and nothing else: the panel already is a surface.
                        .SetContent(UILayout.Stack(10)
                            .SetWidth(UILayoutLength.Absolute(220))
                            .AddChild(UIText.Label("Show"))
                            .AddChild(new SwitchComponent().SetTitle("Production only").SetValue(true))
                            .AddChild(new SwitchComponent().SetTitle("Mine only"))
                            .AddChild(new SelectComponent()
                                .SetTitle("Region")
                                .SetPlaceholder("Any region")
                                .SetShowClearButton()
                                .SetOptions(
                                [
                                    new OptionItem { Id = "eu-west", Title = "Europe West" },
                                    new OptionItem { Id = "us-east", Title = "US East" },
                                    new OptionItem { Id = "ap-south", Title = "Asia South" }
                                ])
                            )
                        )
                    )
                ),
            note: "The filter is a flyout (`AddAction(FlyoutComponent)`): its panel opens from the button at the strip's end, whichever page is in front. The + is the releases page's own (`AddTabAction`), there only while that page is; a flyout may be a page's own as well."
        );
    }

    /// <summary>
    /// A caption that carries a number, saying what is behind the page before it is opened.
    /// </summary>
    private static ContainerComponent CreateCountGroup()
    {
        return DemoUI.CreateExample("Badges & counters on tabs",
            new SurfaceComponent()
                .SetMaxWidth(UILayoutLength.Absolute(460))
                .SetContent(new TabsComponent()
                    .AddTab("inbox",
                        new TabCaptionComponent().SetTitle("Inbox").SetBadgeTitle("3").SetBadgeVariant(UIBadgeVariant.Danger),
                        UILayout.Stack(10)
                            .AddChild(new TextComponent()
                                .SetIcon(DemoIcons.Outline(DemoIcons.Mail))
                                .SetTitle("The rollout plan for release 483")
                                .SetTitleType(UITextAppearance.Body)
                                .SetDescription("Grace Kim — Two changes since the last review — see the plan.")
                                .SetDescriptionType(UITextAppearance.Caption)
                                .SetDescriptionColor(UIThemeColor.Muted)
                            )
                            .AddChild(new TextComponent()
                                .SetIcon(DemoIcons.Outline(DemoIcons.Mail))
                                .SetTitle("billing #482 failed")
                                .SetTitleType(UITextAppearance.Body)
                                .SetDescription("Health check — 1 of 12 replicas did not answer.")
                                .SetDescriptionType(UITextAppearance.Caption)
                                .SetDescriptionColor(UIThemeColor.Muted)
                            )
                            .AddChild(new TextComponent()
                                .SetIcon(DemoIcons.Outline(DemoIcons.Mail))
                                .SetTitle("Re: on-call next week")
                                .SetTitleType(UITextAppearance.Body)
                                .SetDescription("Ada Lin — I can take Tuesday if you take Thursday.")
                                .SetDescriptionType(UITextAppearance.Caption)
                                .SetDescriptionColor(UIThemeColor.Muted)
                            )
                    )
                    .AddTab("archived", "Archived", UILayout.Stack(10)
                        .AddChild(new TextComponent()
                            .SetIcon(DemoIcons.Outline(DemoIcons.Mail))
                            .SetTitle("Retro notes")
                            .SetDescription("Grace Kim — Three things to keep, one to stop.")
                            .SetDescriptionType(UITextAppearance.Caption)
                            .SetDescriptionColor(UIThemeColor.Muted)
                        )
                    )
                    .AddTab("spam", "Spam", UILayout.Stack(10)
                        .AddChild(new TextComponent()
                            .SetTitle("Nothing here")
                            .SetTitleColor(UIThemeColor.Muted)
                        )
                    )
                )
        );
    }

    /// <summary>
    /// A segmented mode switch (<c>ButtonGroupComponent</c>) scoped to one tab via <c>AddTabAction</c>, aligned flush with the
    /// <c>UILayout.Ends</c> header switcher above it and hidden cleanly on tabs that do not use it.
    /// </summary>
    private static ContainerComponent CreateModeSwitchGroup()
    {
        return DemoUI.CreateExample("Per-tab segmented mode switch",
            new SurfaceComponent()
                .SetMaxWidth(UILayoutLength.Absolute(460))
                .SetContent(UILayout.Stack(10)
                    .AddChild(UILayout.Ends(
                        UIText.Label("Run statistics"),
                        new ButtonGroupComponent("demo-tabs-scope-switch")
                            .SetSize(UISize.Small)
                            .SetSelectedKey("overview")
                            .SetItems(
                            [
                                new ButtonItem { Id = "overview", Title = "Overview" },
                                new ButtonItem { Id = "turn", Title = "Per turn" }
                            ])
                    ))
                    .AddChild(new TabsComponent("demo-tabs-stats")
                        .AddTab("tokens", "Context and tokens", UILayout.Stack(10)
                            .AddChild(new TextComponent()
                                .SetTitle("14 280 / 128 000 tokens")
                                .SetDescription("11.2 % of context window")
                                .SetDescriptionType(UITextAppearance.Caption)
                                .SetDescriptionColor(UIThemeColor.Muted)
                            )
                            .AddChild(new TextComponent()
                                .SetTitle("System 1 840 · History 11 920 · Output 520")
                                .SetDescription("Prompt and completion split")
                                .SetDescriptionType(UITextAppearance.Caption)
                                .SetDescriptionColor(UIThemeColor.Muted)
                                .ShownWhen("demo-tabs-detail-switch", ISelectedKeyComponent.SelectedKeyProperty, UIComparisonOperator.Equal, "detailed")
                            )
                        )
                        .AddTab("timing", "Speed and time", UILayout.Stack(10)
                            .AddChild(new TextComponent()
                                .SetTitle("84.6 tok/s · 310 ms to first token")
                                .SetDescription("6.1 s total wall time")
                                .SetDescriptionType(UITextAppearance.Caption)
                                .SetDescriptionColor(UIThemeColor.Muted)
                            )
                        )
                        .AddTabAction("tokens", new ButtonGroupComponent("demo-tabs-detail-switch")
                            .SetSize(UISize.Small)
                            .SetSelectedKey("compact")
                            .SetItems(
                            [
                                new ButtonItem { Id = "compact", Title = "Compact" },
                                new ButtonItem { Id = "detailed", Title = "Detailed" }
                            ])
                        )
                    )
                ),
            note: "A segmented switch (`AddTabAction(key, ButtonGroupComponent)`) aligns with `UILayout.Ends` above it and hides with zero height shift when switching to a tab without actions."
        );
    }

    /// <summary>
    /// The pair that look the same: regions the view wrote, against one template over a collection.
    /// </summary>
    private static ContainerComponent CreateAgainstViewGroup()
    {
        DemoDocumentItem[] documents =
        [
            new() { Id = "incident", Title = "incident-report.md", Order = 1, CanRemove = false, Body = "One template, rendered once per document." },
            new() { Id = "health", Title = "health-check.cs", Order = 2, CanRemove = false, Body = "The same paragraph, bound to a different item." },
            new() { Id = "server", Title = "server.json", Order = 3, CanRemove = false, Body = "Add a document to the collection and a tab appears." }
        ];

        return DemoUI.CreateExample("Static TabsComponent vs bound TabsViewComponent",
            UILayout.Columns(32,
                DemoUI.CreateLabelled("Tabs — pages are regions the view wrote", new TabsComponent()
                    .AddTab("incident", "incident-report.md", UILayout.Stack(10).AddChild(new ParagraphComponent().SetDescription("A paragraph, written for this page.")))
                    .AddTab("health", "health-check.cs", UILayout.Stack(10).AddChild(new TextComponent().SetIcon(DemoIcons.Outline(DemoIcons.File)).SetTitle("A text row, written for this one.")))
                    .AddTab("server", "server.json", UILayout.Stack(10).AddChild(new SwitchComponent().SetTitle("And a switch for the third.")))
                ),
                DemoUI.CreateLabelled("TabsView — pages are one template over a collection", new TabsViewComponent()
                    .SetItems(documents)
                    .SetPageTemplate(new ParagraphComponent()
                        .BindDescription<DemoDocumentItem>(static x => x.Body, UIBindingScope.Relative)
                        .SetMargin(UIThickness.All(0, 4, 0, 0))
                    )
                )
            ),
            columns: 24
        );
    }

    private static ContainerComponent CreateAddressAndSelectionMatrixGroup()
        => DemoUI.CreateExample("Nested query-synced tabs (SetAddressKey) & SelectionStyle matrix",
            UILayout.Columns(24,
                new SurfaceComponent()
                    .SetContent(UILayout.Stack(10,
                        UIText.Label("Query-synced inner strip (SetAddressKey(\"section\"))"),
                        new TabsComponent()
                            .SetAddressKey("section")
                            .AddTab("overview", new TabCaptionComponent().SetIcon(DemoIcons.Outline(DemoIcons.LayoutDashboard)).SetTitle("Overview"), UIText.Note("URL keeps `?tab=styles` on the outer page and adds `&section=...` when you switch here."))
                            .AddTab("traffic", new TabCaptionComponent().SetIcon(DemoIcons.Outline(DemoIcons.Refresh)).SetTitle("Traffic").SetBadgeTitle("Live").SetBadgeVariant(UIBadgeVariant.Success), UIText.Note("14,200 req/s across eu-west and eu-north."))
                            .AddTab("quotas", new TabCaptionComponent().SetIcon(DemoIcons.Outline(DemoIcons.Sliders)).SetTitle("Quotas"), UIText.Note("8 of 24 dedicated nodes allocated."))
                    )),
                UILayout.Stack(14,
                    DemoUI.CreateLabelled("Accent bottom mark (UISelectionStyle.Marked)", new SurfaceComponent().SetContent(new TabsComponent()
                        .SetSelectionStyle(UISelectionStyle.Marked(UISelectionMark.Bottom, UIThemeColor.Accent))
                        .AddTab("a", "Overview", UIText.Note("Accent underline mark."))
                        .AddTab("b", "Logs", UIText.Note("Streaming replica logs."))
                    )),
                    DemoUI.CreateLabelled("Primary tinted ground (UISelectionStyle.Ground)", new SurfaceComponent().SetContent(new TabsComponent()
                        .SetSelectionStyle(UISelectionStyle.Ground(UIThemeColor.Primary))
                        .AddTab("a", "Production", UIText.Note("Filled ground selection pill."))
                        .AddTab("b", "Staging", UIText.Note("Canary environment."))
                    ))
                )
            ),
            columns: 24,
            note: "Multiple `TabsComponent` strips on one page bind distinct query parameters (`tab` and `section`) without colliding."
        );
}
