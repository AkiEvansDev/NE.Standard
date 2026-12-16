using DemoApp.Controllers.Mechanisms;
using DemoApp.Views.Base;

namespace DemoApp.Views.Mechanisms;

/// <summary>
/// Reaching pages other than the one that asked: a topic every open copy of this page takes, and every page of the signed-in account.
/// </summary>
/// <remarks>Seen with two pages open — two tabs, or two browsers for two sessions; the chat screen does the same with its rooms.</remarks>
internal sealed class PagesView : DemoMechanismView, IUIViewDefinition
{
    private const string Words = "demo.mechanisms.pages.";

    public static string ViewKey => "demo.mechanisms.pages";

    protected override string ComponentRoute => "/mechanisms/pages";
    protected override string Header => "demo.mechanisms.pages.header";
    protected override string HeaderDescription => "demo.mechanisms.pages.description";

    protected override void DrawContent(WrapPanelComponent container)
        => _ = container.AddChildren(CreateCopiesGroup(), CreateTopicGroup(), CreateUserGroup(), CreateViewersGroup());

    private static ContainerComponent CreateCopiesGroup()
        => DemoUI.CreateExample(Words + "copies.title",
            UILayout.Stack(12,
                UILayout.Row(16)
                    .AddChild(CreateCopyLink("demo.mechanisms.pages.copies.plain", "/mechanisms/pages"))
                    .AddChild(CreateCopyLink("demo.mechanisms.pages.copies.a", "/mechanisms/pages?copy=a"))
                    .AddChild(CreateCopyLink("demo.mechanisms.pages.copies.b", "/mechanisms/pages?copy=b")),
                UILayout.Row(12)
                    .AddChild(new BadgeComponent()
                        .SetVerticalAlignment(UIAlignment.Center)
                        .SetVariant(UIBadgeVariant.Primary)
                        .BindTitle<CopiesPagesGroupContext>(static x => x.Which, UIBindingScope.Relative)
                    )
                    .AddChild(new ButtonComponent()
                        .SetVariant(UIButtonVariant.Ghost)
                        .SetIcon(DemoIcons.Outline(DemoIcons.Add))
                        .SetTitle("demo.mechanisms.pages.copies.press")
                        .OnClick(nameof(PagesController.PressCopy))
                    )
                    .AddChild(new BadgeComponent()
                        .SetVerticalAlignment(UIAlignment.Center)
                        .SetVariant(UIBadgeVariant.Surface)
                        .BindTitle<CopiesPagesGroupContext>(static x => x.Presses, UIBindingScope.Relative)
                    ),
                new TextInputComponent()
                    .SetTitle("demo.mechanisms.pages.copies.draft")
                    .BindValue<CopiesPagesGroupContext>(static x => x.Draft, UIBindingScope.Relative)
            ),
            note: Words + "copies.note",
            context: nameof(PagesController.CopiesGroup),
            controller: [DemoCode.Of<CopiesPagesGroupContext>(), DemoCode.Of<PagesController>(nameof(PagesController.CopyParameter), nameof(PagesController.CopiesGroup), "OnNavigatedAsync", nameof(PagesController.PressCopy))],
            words: true
        );

    private static LinkComponent CreateCopyLink(string title, string url)
        => new LinkComponent()
            .SetVerticalAlignment(UIAlignment.Center)
            .SetTitle(title)
            .SetUrl(url);

    private static ContainerComponent CreateTopicGroup()
        => DemoUI.CreateExample(Words + "topic.title",
            UILayout.Row(12)
                .AddChild(new ButtonComponent()
                    .SetVariant(UIButtonVariant.Primary)
                    .SetIcon(DemoIcons.Outline(DemoIcons.Send))
                    .SetTitle("demo.mechanisms.pages.topic.wave")
                    .OnClick(nameof(PagesController.WaveAsync))
                )
                .AddChild(new ButtonComponent()
                    .SetVariant(UIButtonVariant.Ghost)
                    .BindTitle<TopicPagesGroupContext>(static x => x.ListenTitle, UIBindingScope.Relative)
                    .OnClick(nameof(PagesController.ToggleListening))
                )
                .AddChild(new BadgeComponent()
                    .SetVerticalAlignment(UIAlignment.Center)
                    .SetVariant(UIBadgeVariant.Surface)
                    .BindTitle<TopicPagesGroupContext>(static x => x.Heard, UIBindingScope.Relative)
                ),
            note: Words + "topic.note",
            context: nameof(PagesController.TopicGroup),
            controller: [DemoCode.Of<TopicPagesGroupContext>(), DemoCode.Of<PagesController>(nameof(PagesController.WaveTopic), nameof(PagesController.TopicGroup), "OnInitializeAsync", nameof(PagesController.WaveAsync), "HearWave", nameof(PagesController.ToggleListening))],
            words: true
        );

    private static ContainerComponent CreateUserGroup()
        => DemoUI.CreateExample(Words + "user.title",
            UILayout.Row(12)
                .AddChild(new ButtonComponent()
                    .SetVariant(UIButtonVariant.Primary)
                    .SetIcon(DemoIcons.Outline(DemoIcons.Bell))
                    .SetTitle("demo.mechanisms.pages.user.notify")
                    .OnClick(nameof(PagesController.NotifyAccountAsync))
                )
                .AddChild(new ButtonComponent()
                    .SetVariant(UIButtonVariant.Ghost)
                    .SetIcon(DemoIcons.Outline(DemoIcons.Send))
                    .SetTitle("demo.mechanisms.pages.user.smart")
                    .OnClick(nameof(PagesController.NotifyUserSmartAsync))
                )
                .AddChild(new LinkComponent()
                    .SetVerticalAlignment(UIAlignment.Center)
                    .SetTitle("demo.mechanisms.pages.user.sign-in")
                    .SetUrl("/screens/sign-in?returnUrl=%2Fmechanisms%2Fpages")
                ),
            note: Words + "user.note",
            context: nameof(PagesController.UserGroup),
            controller: [DemoCode.Of<PagesController>(nameof(PagesController.UserGroup), nameof(PagesController.NotifyAccountAsync), nameof(PagesController.NotifyUserSmartAsync))],
            words: true
        );

    private static ContainerComponent CreateViewersGroup()
        => DemoUI.CreateExample(Words + "viewers.title",
            UILayout.Stack(12)
                .AddChild(UILayout.Row(12)
                    .AddChild(new SelectComponent()
                        .SetAppearance(UIInputAppearance.Filled)
                        .SetTitle(Words + "viewers.audience")
                        .SetWidth(UILayoutLength.Absolute(180))
                        .SetOptions(
                        [
                            new OptionItem { Id = "Visible", Title = Words + "viewers.visible" },
                            new OptionItem { Id = "Connected", Title = Words + "viewers.connected" },
                            new OptionItem { Id = "All", Title = Words + "viewers.all" }
                        ])
                        .BindValue<ViewersPagesGroupContext>(static x => x.Audience, UIBindingScope.Relative)
                    )
                    .AddChild(new ButtonComponent()
                        .SetVariant(UIButtonVariant.Primary)
                        .SetVerticalAlignment(UIAlignment.End)
                        .SetMargin(UIThickness.All(0, 0, 0, 2))
                        .SetIcon(DemoIcons.Outline(DemoIcons.Send))
                        .SetTitle("demo.mechanisms.pages.topic.wave")
                        .OnClick(nameof(PagesController.WaveToAudienceAsync))
                    )
                )
                .AddChild(new BadgeComponent()
                    .SetHorizontalAlignment(UIAlignment.Start)
                    .SetVariant(UIBadgeVariant.Surface)
                    .BindTitle<ViewersPagesGroupContext>(static x => x.Lifecycle, UIBindingScope.Relative)
                ),
            note: Words + "viewers.note",
            context: nameof(PagesController.ViewersGroup),
            controller: [DemoCode.Of<ViewersPagesGroupContext>(), DemoCode.Of<PagesController>(nameof(PagesController.ViewersGroup), nameof(PagesController.WaveToAudienceAsync), "OnVisibilityChangedAsync", "OnDetachedAsync")],
            words: true
        );
}
