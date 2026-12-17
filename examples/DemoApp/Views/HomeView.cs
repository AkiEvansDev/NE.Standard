using System.Globalization;
using DemoApp.Views.Base;

namespace DemoApp.Views;

internal sealed class HomeView : DemoView, IUIViewDefinition
{
    private const string HeroAutoscalingId = "home-hero-autoscale";
    private const string HeroRegionId = "home-hero-region";

    private static readonly OptionItem[] HeroRegions =
    [
        new OptionItem { Id = "eu-west", Title = "Europe West · Amsterdam" },
        new OptionItem { Id = "us-east", Title = "US East · Ashburn" },
        new OptionItem { Id = "ap-south", Title = "Asia South · Singapore" }
    ];

    public static string ViewKey => "demo.home";

    protected override string ComponentRoute => "/";
    protected override string Header => "demo.home.header";
    protected override string HeaderDescription => "demo.home.description";

    protected override void DrawContent(WrapPanelComponent container)
    {
        _ = container
            .AddChild(CreateHeroShowcaseGroup())
            .AddChild(DemoUI.CreateSectionHeading("demo.home.band.foundation"))
            .AddChild(CreateSectionBand(DemoUI.NavBands[0]))
            .AddChild(DemoUI.CreateSectionHeading("demo.home.band.components"))
            .AddChild(CreateSectionBand(DemoUI.NavBands[1]));
    }

    private static ContainerComponent CreateHeroShowcaseGroup()
    {
        return DemoUI.CreateGroup(null, "demo.home.hero.title",
            content => _ = content.AddChild(new WrapPanelComponent()
                .SetSpacing(16)
                .SetLineSpacing(16)
                .SetPlacement(1, 1, 24, 1)
                .AddChild(CreateClientRulesCard().SetPlacement(1, 1, 24, 1, md: UIGridPlacement.At(1, 1, 12, 1)))
                .AddChild(CreateThemeIslandCard().SetPlacement(1, 1, 24, 1, md: UIGridPlacement.At(1, 1, 12, 1)))
            ),
            columns: 24,
            note: "demo.home.hero.note"
        );
    }

    private static CardComponent CreateClientRulesCard()
    {
        const string Snippet = "dotnet add package NE.Standard.UI.Web";

        return UICard.Create("Zero-round-trip client rules", "Declarative state presets and clipboard effects run immediately in the browser even on static cached routes.",
            UILayout.Stack(12,
                new SelectComponent(HeroRegionId)
                    .SetTitle("Target region")
                    .SetOptions(HeroRegions)
                    .SetValue("eu-west"),
                new SwitchComponent(HeroAutoscalingId)
                    .SetTitle("Enable burst autoscaling")
                    .SetValue(true),
                UIMessage.Info("Autoscaling active", "Horizontal replica scaling between 4 and 16 nodes runs automatically in the selected region.")
                    .ShownWhen(HeroAutoscalingId),
                UILayout.Ends(
                    new TextInputComponent()
                        .SetIsReadOnly(true)
                        .SetAccessibleName("Install command")
                        .SetValue(Snippet),
                    UIButtons.Outline("Copy CLI", DemoIcons.Outline(DemoIcons.Copy))
                        .InteractOn(EventNames.Click, CopyToClipboardEffect.Literal(Snippet))
                ),
                UILayout.Row(16,
                    new LinkComponent()
                        .SetIcon(DemoIcons.Outline(DemoIcons.Screens))
                        .SetTitle("Open screens")
                        .SetUrl("/screens/catalogue"),
                    new LinkComponent()
                        .SetIcon(DemoIcons.Outline(DemoIcons.Palette))
                        .SetTitle("Explore presets")
                        .SetUrl("/design/presets")
                )
            ),
            DemoIcons.Outline(DemoIcons.Bolt)
        );
    }

    private static SurfaceComponent CreateThemeIslandCard()
    {
        return new SurfaceComponent()
            .SetTheme(UIThemeMode.Dark)
            .SetSurface(UISurfaceStyle.Background)
            .SetBorderThickness(UIThickness.Uniform(1))
            .SetPadding(UIThickness.Uniform(16))
            .SetContent(UILayout.Stack(12,
                UILayout.Ends(
                    UIText.WithBadges("Orvane Cloud · Forced Dark Island",
                    [
                        new BadgeItem { BadgeTitle = "SetTheme(Dark)", BadgeVariant = UIBadgeVariant.Primary },
                        new BadgeItem { BadgeTitle = "99.98 % SLA", BadgeVariant = UIBadgeVariant.Success }
                    ], DemoIcons.Outline(DemoIcons.Server)),
                    new BadgeComponent().SetVariant(UIBadgeVariant.Accent).SetTitle("net11.0")
                ),
                new TabsComponent()
                    .AddTab("cluster", "Cluster", UILayout.Stack(10,
                        UIDetails.List(
                            ("Primary region", "eu-west · 12 replicas"),
                            ("Wire protocol", "SSR + SignalR binary/JSON"),
                            ("p95 latency", "18 ms")
                        ).SetBorderThickness(UIThickness.Uniform(0)),
                        new ProgressComponent().SetValue(76).SetShowValue(true)
                    ))
                    .AddTab("routes", "Flagship routes", UILayout.Row(8,
                        new LinkComponent().SetTitle("Chat workspace").SetUrl("/screens/chat"),
                        new LinkComponent().SetTitle("File explorer").SetUrl("/screens/files"),
                        new LinkComponent().SetTitle("Admin & RBAC").SetUrl("/screens/admin"),
                        new LinkComponent().SetTitle("Checkout flow").SetUrl("/screens/checkout"),
                        new LinkComponent().SetTitle("Table & sorting").SetUrl("/items/table"),
                        new LinkComponent().SetTitle("Color tokens").SetUrl("/design/colors")
                    ))
            ));
    }

    private static WrapPanelComponent CreateSectionBand(DemoUI.NavSection[] sections)
    {
        WrapPanelComponent band = new WrapPanelComponent()
            .SetSpacing(16)
            .SetLineSpacing(16)
            .SetPlacement(1, 1, 24, 1);

        foreach (DemoUI.NavSection section in sections)
            _ = band.AddChild(CreateSectionCard(section));

        return band;
    }

    private static SurfaceComponent CreateSectionCard(DemoUI.NavSection section)
    {
        (string Route, string Label)[] allLinks = [.. section.Links];
        StackPanelComponent familiesStack = UILayout.Stack(10);

        for (var i = 0; i < section.Families.Length; i++)
        {
            if (i > 0)
                _ = familiesStack.AddChild(new SeparatorComponent());

            StackPanelComponent row = UILayout.Row(12);

            foreach ((var route, var label) in section.Families[i])
            {
                _ = row.AddChild(new LinkComponent()
                    .SetTitle(label)
                    .SetUrl(route)
                );
            }

            _ = familiesStack.AddChild(row);
        }

        return new SurfaceComponent()
            .SetSurface(UISurfaceStyle.Surface)
            .SetPadding(UIThickness.Uniform(16))
            .SetPlacement(1, 1, 24, 1, md: UIGridPlacement.At(1, 1, 12, 1), xl: UIGridPlacement.At(1, 1, 8, 1))
            .SetContent(UILayout.Stack(12,
                UILayout.Ends(
                    UIText.Label(section.Title).SetVerticalAlignment(UIAlignment.Center),
                    new BadgeComponent()
                        .SetVariant(UIBadgeVariant.Surface)
                        .SetVerticalAlignment(UIAlignment.Center)
                        .SetTitle(allLinks.Length.ToString(CultureInfo.InvariantCulture))
                        .AsContentTree()
                ),
                familiesStack
            ));
    }
}
