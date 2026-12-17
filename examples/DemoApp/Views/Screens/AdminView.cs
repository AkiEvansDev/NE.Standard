using DemoApp.Controllers.Screens;
using DemoApp.Views.Base;

namespace DemoApp.Views.Screens;

/// <summary>The console only the admin role opens: key rotation, audited operations, a paged regional node fleet, and a dark telemetry console.</summary>
internal sealed class AdminView : DemoScreenView, IUIViewDefinition
{
    public static string ViewKey => "demo.screens.admin";

    protected override string ComponentRoute => "/screens/admin";
    protected override string Header => "demo.screens.admin.header";
    protected override string HeaderDescription => "demo.screens.admin.description";

    protected override IVisualComponent CreateContent()
        => UILayout.Stack(0,
            UIPage.Banner(UIMessage.Info("Privileged admin session", "Every command on this console is recorded by [AuditCommand] after execution.", dismissible: true)).AsContentTree(),
            base.CreateContent()
        );

    protected override IVisualComponent CreateScreen()
        => new TabsComponent()
            .SetAddressKey("tab")
            .SetPlacement(1, 1, 24, 1)
            .AddTab("operations", "Operations & Fleet", UILayout.Stack(20,
                UILayout.Columns(16, UIAlignment.Stretch, CreateKey(), CreateAudit()),
                CreateFleetCard()
            ))
            .AddTab("telemetry", "Dark Telemetry & Runbooks", CreateTelemetryConsole());

    private static CardComponent CreateKey()
        => UICard.Create("Signing key", null, UILayout.Stack(12,
            UIText.Note().BindDescription<AdminController>(static x => x.KeyLine),
            UILayout.Row(8,
                UIButtons.Primary("Rotate the key", DemoIcons.Outline(DemoIcons.Refresh))
                    .OnClickShowingLoading(nameof(AdminController.RotateKeyAsync)),
                UIButtons.Danger("Purge the audit trail").OnClick(nameof(AdminController.PurgeAudit)),
                UIButtons.Ghost("Back to the account").OnClick(nameof(AdminController.BackToAccount))
            )
        ), DemoIcons.Outline(DemoIcons.Shield));

    private static CardComponent CreateAudit()
        => UICard.Create("Audit trail", "The same trail the account page shows; press Refresh after a command to read entries written post-execution.", UILayout.Stack(12,
            UIText.Paragraph().BindDescription<AdminController>(static x => x.AuditLines),
            UIButtons.Toolbar(
                UIButtons.Ghost("Refresh", DemoIcons.Outline(DemoIcons.Refresh)).OnClick(nameof(AdminController.RefreshAudit))
            )
        ), DemoIcons.Outline(DemoIcons.History));

    private static CardComponent CreateFleetCard()
        => UICard.Create("Regional node fleet", "Paged server table with multi-selection, live load bars, and a bound CommandBar.", UILayout.Stack(12,
            new CommandBarComponent()
                .SetSpacing(4)
                .SetGroupSeparator(UIGroupSeparator.Rule)
                .BindItems<AdminController>(static x => x.FleetCommands)
                .OnItemClickWithItemKey(nameof(AdminController.RunFleetCommandAsync)),
            new TableComponent(AdminController.FleetTableId)
                .BindSource<AdminController>(static x => x.Fleet)
                .SetWindowSize(AdminController.FleetPageSize)
                .SetPaging(true)
                .SetHorizontalScroll(UIScrollMode.Auto)
                .SetSelectionMode(UISelectionMode.Many)
                .BindSelectedKeys<AdminController>(static x => x.SelectedNodes)
                .SetRowHoverable(true)
                .AddTextColumn("Host", nameof(DemoAdminNodeRow.Host), UIGridUnit.Star(1.4, min: 160))
                .AddTextColumn("Region", nameof(DemoAdminNodeRow.Region), UIGridUnit.Absolute(112))
                .AddTextColumn("Plan", nameof(DemoAdminNodeRow.Plan), UIGridUnit.Star(1.2, min: 150))
                .AddColumn("CPU load", new ProgressComponent()
                    .BindValue<DemoAdminNodeRow>(static x => x.CpuPercent, UIBindingScope.Relative)
                    .SetShowValue(true),
                    UIGridUnit.Star(1.3, min: 160)
                )
                .AddTextColumn("p95", nameof(DemoAdminNodeRow.Latency), UIGridUnit.Absolute(88), UITextAlignment.End)
                .AddColumn("State", new TextComponent()
                    .BindBadgeTitle<DemoAdminNodeRow>(static x => x.State, UIBindingScope.Relative)
                    .BindBadgeVariant<DemoAdminNodeRow>(static x => x.StateVariant, UIBindingScope.Relative),
                    UIGridUnit.Absolute(116)
                ),
            UILayout.Ends(
                UIText.Note().BindDescription<AdminController>(static x => x.FleetNote),
                new PagerComponent().SetTarget(AdminController.FleetTableId)
            )
        ), DemoIcons.Outline(DemoIcons.Server));

    private static SurfaceComponent CreateTelemetryConsole()
        => DemoUI.CreateDarkIsland(UILayout.Stack(16,
                UILayout.Ends(
                    UIText.WithBadges("NOC Telemetry Island · Forced Dark Theme",
                    [
                        new BadgeItem { BadgeTitle = "Live probes", BadgeVariant = UIBadgeVariant.Success },
                        new BadgeItem { BadgeTitle = "SetTheme(Dark)", BadgeVariant = UIBadgeVariant.Primary }
                    ], DemoIcons.Outline(DemoIcons.Bolt)),
                    UILayout.Row(10,
                        new ButtonGroupComponent()
                            .SetSize(UISize.Small)
                            .SetSelectedKey("1h")
                            .SetItems(
                            [
                                new ButtonItem { Id = "15m", Title = "15m" },
                                new ButtonItem { Id = "1h", Title = "1h" },
                                new ButtonItem { Id = "24h", Title = "24h" }
                            ]),
                        new SpinnerComponent().SetSize(UISize.Small).SetTitle("Streaming WAL metrics"),
                        UIButtons.Outline("Step canary +20 %").SetSize(UISize.Small).OnClick(nameof(AdminController.AdvanceCanary))
                    )
                ),
                UIPage.Labelled("Release 483 canary traffic gate",
                    new ProgressComponent()
                        .BindValue<AdminController>(static x => x.CanaryProgress)
                        .SetShowValue(true)
                ),
                new ScrollContainerComponent()
                    .HorizontalScrollOnly()
                    .AddChild(new PaneContainerComponent()
                        .SetWidth(UILayoutLength.Fill())
                        .SetMinWidth(UILayoutLength.Absolute(520))
                        .SetHeight(UILayoutLength.Absolute(180))
                        .SetBorderThickness(UIThickness.Uniform(1))
                        .SetBorderColor(UIThemeColor.Border)
                        .SetBorderRadius(UICornerRadius.Uniform(8))
                        .SetColumn(13, UIGridUnit.Auto())
                        .SetRow(1, UIGridUnit.Star())
                        .SetOverflow(UIOverflow.Hidden)
                        .AddPane("regions", UIGridPlacement.At(1, 1, 12, 1), new ContainerComponent()
                            .SetPadding(UIThickness.Uniform(12))
                            .AddChild(UIDetails.List(
                                ("eu-west · Amsterdam", "18 ms p95 · 4 replicas"),
                                ("us-east · Ashburn", "24 ms p95 · 2 replicas"),
                                ("ap-south · Singapore", "31 ms p95 · 2 replicas")
                            ).SetBorderThickness(UIThickness.Uniform(0)).SetPlacement(1, 1, 24, 1))
                        )
                        .AddPane("quorum", UIGridPlacement.At(14, 1, 11, 1), new ContainerComponent()
                            .SetPadding(UIThickness.Uniform(12))
                            .AddChild(UIDetails.List(
                                ("etcd quorum", "3 of 3 voters healthy"),
                                ("WAL replication lag", "0.4 MB"),
                                ("Last snapshot", "12 min ago")
                            ).SetBorderThickness(UIThickness.Uniform(0)).SetPlacement(1, 1, 24, 1))
                        )
                        .AddChild(new GridSplitterComponent().SetPlacement(13, 1, 1, 1))
                    ),
                new AccordionComponent()
                    .AddChild(new ExpanderComponent()
                        .SetExpanded(true)
                        .ConfigureDefaultHeader(static h => h.SetTitle("1. Primary DB disk saturation runbook").SetBadgeTitle("Sev 2").SetBadgeVariant(UIBadgeVariant.Warning))
                        .SetContent(UIText.Paragraph("Shift archive snapshots to object storage in eu-west, lower alert threshold from 95 % to 80 %, and resize replica before primary failover."))
                    )
                    .AddChild(new ExpanderComponent()
                        .SetCollapsed()
                        .ConfigureDefaultHeader(static h => h.SetTitle("2. Signing key rotation checklist").SetBadgeTitle("Security").SetBadgeVariant(UIBadgeVariant.Info))
                        .SetContent(UIText.Paragraph("Rotate the Ed25519 signing key during low-churn hours; active SignalR sessions re-validate on their next token refresh."))
                    )
            ), padding: 20);
}
