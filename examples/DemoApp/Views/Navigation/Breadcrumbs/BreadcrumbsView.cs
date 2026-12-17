using System.Collections.Generic;
using DemoApp.Controllers.Base;
using DemoApp.Controllers.Navigation.Breadcrumbs;
using DemoApp.Views.Base;

namespace DemoApp.Views.Navigation.Breadcrumbs;

/// <summary>
/// One trail and every property that can be bound to it; then what a trail is for, and the one thing it is confused with.
/// </summary>
/// <remarks>
/// Most rows move a step rather than the trail; the mark is not bindable, so the preview is drawn with each. The steps are in order,
/// the last one is the page, and each of the others leads somewhere above it.
/// </remarks>
internal sealed class BreadcrumbsView : DemoComponentView, IUIViewDefinition
{
    private const string MainGroup = nameof(DemoStandardController.MainGroup);
    private const string TrailGroup = nameof(BreadcrumbsController.TrailGroup);

    public static string ViewKey => "demo.navigation.breadcrumbs";

    protected override string ComponentRoute => "/navigation/breadcrumbs";
    protected override string Header => "demo.navigation.breadcrumbs.header";
    protected override string HeaderDescription => "demo.navigation.breadcrumbs.description";

    protected override ContainerComponent CreatePreview()
        => DemoUI.CreatePreview(260,
            ("The default mark", frame => frame.AddChild(Bind(new BreadcrumbsComponent()))),
            ("Separator = \"/\"", frame => frame.AddChild(Bind(new BreadcrumbsComponent().SetSeparator("/"))))
        );

    private static BreadcrumbsComponent Bind(BreadcrumbsComponent trail)
        => trail
            .BindStandard()
            .BindSpacing<BreadcrumbsController>(static x => x.TrailGroup.Spacing)
            .BindItems<BreadcrumbsController>(static x => x.TrailGroup.Steps)
            .SetPlacement(1, 1, 24, 1);

    protected override ContainerComponent CreateOptions()
        => DemoUI.CreateOptions(
            DemoUI.CreateOptionSection(MainGroup, "Standard"),
            DemoUI.CreateOptionSection(TrailGroup, "Trail")
        );

    protected override IVisualComponent[] CreateExamples()
        => DemoUI.CreateColumns([CreateBrowserGroup(), CreatePageHeaderGroup()], [CreateAgainstLinksGroup(), CreateRecordGroup()]);

    protected override IReadOnlyList<DemoComponentTab> CreateExtraTabs()
        => [new DemoComponentTab("styles", "demo.tab.styles", [CreateSeparatorMatrixGroup()])];

    /// <summary>
    /// A folder browser where the trail and the list are one state, so a step carries a command, not an address.
    /// </summary>
    private static ContainerComponent CreateBrowserGroup()
    {
        return DemoUI.CreateExample("A folder browser",
            new SurfaceComponent()
                .SetSurface(UISurfaceStyle.Surface)
                .SetContent(UILayout.Stack(8)
                    .AddChild(new BreadcrumbsComponent()
                        .BindItems<FolderBrowserContext>(static x => x.Path, UIBindingScope.Relative)
                        .OnItemClickWithItemKey(nameof(BreadcrumbsController.Open))
                    )
                    .AddChild(new SeparatorComponent())
                    // Wrapped, one full-width row per entry, not stacked: a stack's rows carry an inset for a wash the action wears itself.
                    .AddChild(new ItemsViewComponent()
                        .BindItems<FolderBrowserContext>(static x => x.Entries, UIBindingScope.Relative)
                        .SetLayoutType(UIItemsLayoutType.Wrap)
                        .SetSpacing(2)
                        .SetTemplate(new ActionComponent()
                            .SetVariant(UIButtonVariant.Ghost)
                            .SetSize(UISize.Small)
                            .BindIcon<TextItem>(static x => x.Icon, UIBindingScope.Relative)
                            .BindTitle<TextItem>(static x => x.Title, UIBindingScope.Relative)
                            .OnClick(nameof(BreadcrumbsController.Open), UIAction.ArgCurrentItemKey("id"))
                            .SetPlacement(1, 1, 24, 1)
                        )
                    )
                ),
            context: nameof(BreadcrumbsController.Browser)
        );
    }

    /// <summary>
    /// A trail longer than its column, which wraps rather than collapsing the middle.
    /// </summary>
    private static ContainerComponent CreatePageHeaderGroup()
    {
        return DemoUI.CreateExample("A page header",
            new SurfaceComponent()
                .SetSurface(UISurfaceStyle.Surface)
                .SetContent(UILayout.Stack(12)
                    .AddChild(new BreadcrumbsComponent().SetItems(
                    [
                        new BreadcrumbItem { Id = "settings", Title = "Settings", Icon = DemoIcons.Outline(DemoIcons.Settings), Url = "/screens/settings" },
                        new BreadcrumbItem { Id = "accounts", Title = "Accounts", Url = "/screens/account" },
                        new BreadcrumbItem { Id = "copperline", Title = "Copperline Retail", Url = "/screens/admin" },
                        new BreadcrumbItem { Id = "members", Title = "Members", Url = "/screens/admin" },
                        new BreadcrumbItem { Id = "invitations", Title = "Invitations" }
                        ])
                    )
                    .AddChild(new TextComponent()
                        .SetTitle("Invitations")
                        .SetTitleType(UITextAppearance.Title)
                        .SetDescription("Three pending, one expired last week.")
                        .SetDescriptionColor(UIThemeColor.Muted)
                    )
                )
        );
    }

    /// <summary>
    /// The pair that look the same: a row of links says nothing about nesting or where you are, and a trail says both.
    /// </summary>
    private static ContainerComponent CreateAgainstLinksGroup()
    {
        return DemoUI.CreateExample("Breadcrumbs vs standalone links",
            new SurfaceComponent()
                .SetSurface(UISurfaceStyle.Surface)
                .SetContent(UILayout.Stack(12)
                    .AddChild(UIText.Label("Three links — three places"))
                    .AddChild(new StackPanelComponent()
                        .SetOrientation(UIOrientation.Horizontal)
                        .SetSpacing(16)
                        .AddChild(new LinkComponent()
                            .SetTitle("Catalogue")
                            .SetUrl("/screens/catalogue")
                            .SetTitleType(UITextAppearance.Body)
                            .SetHorizontalAlignment(UIAlignment.Start)
                        )
                        .AddChild(new LinkComponent()
                            .SetTitle("Files")
                            .SetUrl("/screens/files")
                            .SetTitleType(UITextAppearance.Body)
                            .SetHorizontalAlignment(UIAlignment.Start)
                        )
                        .AddChild(new LinkComponent()
                            .SetTitle("Admin")
                            .SetUrl("/screens/admin")
                            .SetTitleType(UITextAppearance.Body)
                            .SetHorizontalAlignment(UIAlignment.Start)
                        )
                    )
                    .AddChild(new SeparatorComponent())
                    .AddChild(UIText.Label("A trail — one place, and the way back"))
                    .AddChild(new BreadcrumbsComponent().SetItems(
                    [
                        new BreadcrumbItem { Id = "services", Title = "Services", Url = "/screens/catalogue" },
                        new BreadcrumbItem { Id = "panel", Title = "Panel", Url = "/screens/admin" },
                        new BreadcrumbItem { Id = "deploys", Title = "Deploys" }
                        ])
                    )
                )
        );
    }

    /// <summary>
    /// A record's page, where the trail is the way back through what owns it and the last step carries its state.
    /// </summary>
    private static ContainerComponent CreateRecordGroup()
    {
        return DemoUI.CreateExample("Entity hierarchy trail",
            new SurfaceComponent()
                .SetSurface(UISurfaceStyle.Surface)
                .SetContent(UILayout.Stack(12)
                    .AddChild(new BreadcrumbsComponent().SetItems(
                    [
                        new BreadcrumbItem { Id = "customers", Title = "Customers", Icon = DemoIcons.Outline(DemoIcons.Groups), Url = "/screens/admin" },
                        new BreadcrumbItem { Id = "copperline", Title = "Copperline Retail", Url = "/screens/checkout" },
                        new BreadcrumbItem { Id = "invoice", Title = "Invoice #4812", BadgeTitle = "Overdue", BadgeVariant = UIBadgeVariant.Danger }
                        ])
                    )
                    .AddChild(new TextComponent()
                        .SetTitle("Invoice #4812")
                        .SetTitleType(UITextAppearance.Title)
                        .SetDescription("Due 12 August · 30 days late · 1 160,00 €")
                        .SetDescriptionColor(UIThemeColor.Muted)
                    )
                )
        );
    }

    private static ContainerComponent CreateSeparatorMatrixGroup()
        => DemoUI.CreateExample("Separator, spacing & badge matrix",
            UILayout.Columns(24,
                new SurfaceComponent()
                    .SetSurface(UISurfaceStyle.Surface)
                    .SetContent(UILayout.Stack(14,
                        DemoUI.CreateLabelled("Default chevron separator", new BreadcrumbsComponent().SetItems(CreateMatrixSample())),
                        new SeparatorComponent(),
                        DemoUI.CreateLabelled("Slash separator (\"/\")", new BreadcrumbsComponent().SetSeparator("/").SetItems(CreateMatrixSample()))
                    )),
                new SurfaceComponent()
                    .SetSurface(UISurfaceStyle.Surface)
                    .SetContent(UILayout.Stack(14,
                        DemoUI.CreateLabelled("Arrow separator (\"→\") · wider spacing (12 px)", new BreadcrumbsComponent().SetSeparator("→").SetSpacing(12).SetItems(CreateMatrixSample())),
                        new SeparatorComponent(),
                        DemoUI.CreateLabelled("Middle-dot separator (\"·\") · compact spacing (4 px)", new BreadcrumbsComponent().SetSeparator("·").SetSpacing(4).SetItems(CreateMatrixSample()))
                    ))
            ),
            columns: 24,
            note: "All ancestor steps point to live application routes; the leaf step renders non-interactive current-location text and optional status badge."
        );

    private static BreadcrumbItem[] CreateMatrixSample()
        =>
        [
            new BreadcrumbItem { Id = "root", Title = "Orvane Cloud", Icon = DemoIcons.Outline(DemoIcons.Cloud), Url = "/screens/admin" },
            new BreadcrumbItem { Id = "region", Title = "eu-west", Url = "/screens/settings" },
            new BreadcrumbItem { Id = "service", Title = "api-gateway", BadgeTitle = "Live", BadgeVariant = UIBadgeVariant.Success }
        ];
}
