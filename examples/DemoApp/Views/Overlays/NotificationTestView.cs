using DemoApp.Controllers.Overlays;
using DemoApp.Views.Base;

namespace DemoApp.Views.Overlays;

/// <summary>
/// A toast says how something went; the line on the page says what it left behind. Five things that push one, one of them with the
/// way back.
/// </summary>
/// <remarks>
/// A notification has no component: a command returns an effect and the client builds the host on demand, in the corner the view asks
/// for. The page is words, not samples: every title, note, button and line is a key, in each of the demo's languages.
/// </remarks>
internal sealed class NotificationTestView : DemoTestView, IUIViewDefinition
{
    private const string DeployGroup = nameof(NotificationTestController.DeployGroup);
    private const string JobGroup = nameof(NotificationTestController.JobGroup);
    private const string StackGroup = nameof(NotificationTestController.StackGroup);
    private const string WrapGroup = nameof(NotificationTestController.WrapGroup);
    private const string UndoGroup = nameof(NotificationTestController.UndoGroup);
    private const string SystemGroup = nameof(NotificationTestController.SystemGroup);
    private const string DeliveryGroup = nameof(NotificationTestController.DeliveryGroup);
    private const string AccountPushGroup = nameof(NotificationTestController.AccountPushGroup);
    private const string Words = "demo.overlays.notification.";

    public static string ViewKey => "demo.overlays.notification.test";

    /// <summary>The demo's shell, plus the top corner for the toasts: placement is the view's, so this page is the one that shows the other corner.</summary>
    public override UIViewOptions Options => base.Options with { NotificationPlacement = UINotificationPlacement.Top };

    protected override string ComponentRoute => "/overlays/notification";
    protected override string Header => "demo.overlays.notification.header";
    protected override string HeaderDescription => "demo.overlays.notification.description";

    protected override void DrawContent(WrapPanelComponent container)
    {
        TabsComponent tabs = new TabsComponent()
            .SetAddressKey("tab")
            .SetPlacement(1, 1, 24, 1)
            .AddTab("toasts", Words + "tab.toasts", DemoUI.CreateTabPanel(
                DemoUI.CreateColumns([CreateDeployGroup(), CreateStackGroup(), CreateSystemGroup()], [CreateJobGroup(), CreateUndoGroup(), CreateWrapGroup()])
            ))
            .AddTab("delivery", Words + "tab.delivery", DemoUI.CreateTabPanel(
                DemoUI.CreateColumns([CreateDeliveryOptionsGroup()], [CreateAccountPushGroup()])
            ));

        _ = container.AddChild(tabs);
    }

    /// <summary>Each target keeps the line its last deploy left; the toast is the moment, the line is the record.</summary>
    private static ContainerComponent CreateDeployGroup()
    {
        return DemoUI.CreateGroup(DeployGroup, Words + "deploy.title",
            content => content.AddChild(new SurfaceComponent()
                .SetContent(UILayout.Stack(12)
                    .AddChild(new ParagraphComponent()
                        .BindDescription<DeployGroupContext>(static x => x.Staging, UIBindingScope.Relative)
                    )
                    .AddChild(new ParagraphComponent()
                        .BindDescription<DeployGroupContext>(static x => x.Production, UIBindingScope.Relative)
                    )
                    .AddChild(UILayout.Row(8)
                        .AddChild(CreateButton(Words + "deploy.staging", nameof(NotificationTestController.DeployStaging), UIButtonVariant.Primary))
                        .AddChild(CreateButton(Words + "deploy.production", nameof(NotificationTestController.DeployProduction), UIButtonVariant.Outline))
                    )
                )
                .SetPlacement(1, 1, 24, 1)
            ),
            note: Words + "deploy.note",
            words: true
        );
    }

    /// <summary>The button waits for its own round trip, and the toast comes at the end of it.</summary>
    private static ContainerComponent CreateJobGroup()
    {
        return DemoUI.CreateGroup(JobGroup, Words + "job.title",
            content => content.AddChild(new SurfaceComponent()
                .SetContent(UILayout.Stack(12)
                    .AddChild(new ParagraphComponent()
                        .BindDescription<JobGroupContext>(static x => x.LastRun, UIBindingScope.Relative)
                    )
                    .AddChild(new ButtonComponent()
                        .OnClickShowingLoading(nameof(NotificationTestController.RunMigrationAsync))
                        .SetVariant(UIButtonVariant.Primary)
                        .SetHorizontalAlignment(UIAlignment.Start)
                        .SetTitle(Words + "job.run")
                    )
                )
                .SetPlacement(1, 1, 24, 1)
            ),
            note: Words + "job.note",
            words: true
        );
    }

    /// <summary>Three in one result, and one more at a time: the host stacks them and each keeps its own timer.</summary>
    private static ContainerComponent CreateStackGroup()
    {
        return DemoUI.CreateGroup(StackGroup, Words + "stack.title",
            content => content.AddChild(new SurfaceComponent()
                .SetContent(UILayout.Stack(12)
                    .AddChild(new ParagraphComponent()
                        .BindDescription<StackGroupContext>(static x => x.Pushed, UIBindingScope.Relative)
                    )
                    .AddChild(UILayout.Row(8)
                        .AddChild(CreateButton(Words + "stack.three", nameof(NotificationTestController.NotifyThree), UIButtonVariant.Outline))
                        .AddChild(CreateButton(Words + "stack.one-more", nameof(NotificationTestController.NotifyOneMore), UIButtonVariant.Ghost))
                    )
                )
                .SetPlacement(1, 1, 24, 1)
            ),
            words: true
        );
    }

    /// <summary>Done at once, and the toast's one button takes it back while it stands: a command of the controller's own, on no button.</summary>
    private static ContainerComponent CreateUndoGroup()
    {
        return DemoUI.CreateGroup(UndoGroup, Words + "undo.title",
            content => content.AddChild(new SurfaceComponent()
                .SetContent(UILayout.Stack(12)
                    .AddChild(new ParagraphComponent()
                        .BindDescription<UndoGroupContext>(static x => x.Scheduled, UIBindingScope.Relative)
                    )
                    .AddChild(CreateButton(Words + "undo.cancel", nameof(NotificationTestController.CancelNextDeploy), UIButtonVariant.Outline))
                )
                .SetPlacement(1, 1, 24, 1)
            ),
            note: Words + "undo.note",
            words: true
        );
    }

    /// <summary>
    /// Off the page: the system's notification while the page is off screen, the toast while it is on; the question is the browser's,
    /// asked in the reader's own press.
    /// </summary>
    private static ContainerComponent CreateSystemGroup()
    {
        return DemoUI.CreateGroup(SystemGroup, Words + "system.title",
            content => content.AddChild(new SurfaceComponent()
                .SetContent(UILayout.Stack(12)
                    .AddChild(new ParagraphComponent()
                        .BindDescription<SystemGroupContext>(static x => x.Permission, UIBindingScope.Relative)
                    )
                    .AddChild(UILayout.Row(8)
                        .AddChild(new ButtonComponent()
                            .InteractOn(EventNames.Click, new RequestNotificationPermissionEffect())
                            .BindVisibility<SystemGroupContext>(static x => x.AskVisibility, UIBindingScope.Relative)
                            .SetVariant(UIButtonVariant.Primary)
                            .SetHorizontalAlignment(UIAlignment.Start)
                            .SetTitle(Words + "system.ask")
                        )
                        .AddChild(CreateButton(Words + "system.notify", nameof(NotificationTestController.NotifyLaterAsync), UIButtonVariant.Outline))
                        .AddChild(CreateButton(Words + "system.notify-now", nameof(NotificationTestController.NotifyNow), UIButtonVariant.Ghost))
                    )
                )
                .SetPlacement(1, 1, 24, 1)
            ),
            note: Words + "system.note",
            words: true
        );
    }

    private static ContainerComponent CreateWrapGroup()
    {
        return DemoUI.CreateGroup(WrapGroup, Words + "wrap.title",
            content => content.AddChild(new SurfaceComponent()
                .SetContent(CreateButton(Words + "wrap.show", nameof(NotificationTestController.NotifyLong), UIButtonVariant.Outline))
                .SetPlacement(1, 1, 24, 1)
            ),
            note: Words + "wrap.note",
            words: true
        );
    }

    private static ContainerComponent CreateDeliveryOptionsGroup()
        => DemoUI.CreateGroup(DeliveryGroup, Words + "delivery.title",
            content => content.AddChild(new SurfaceComponent()
                .SetContent(UILayout.Row(8)
                    .AddChild(CreateButton(Words + "delivery.deep-link", nameof(NotificationTestController.NotifyDeepLink), UIButtonVariant.Primary))
                    .AddChild(CreateButton(Words + "delivery.no-fallback", nameof(NotificationTestController.NotifySystemOnly), UIButtonVariant.Outline))
                )
                .SetPlacement(1, 1, 24, 1)
            ),
            note: Words + "delivery.note",
            words: true
        );

    private static ContainerComponent CreateAccountPushGroup()
        => DemoUI.CreateGroup(AccountPushGroup, Words + "delivery.account-heading",
            content => content.AddChild(new SurfaceComponent()
                .SetContent(UILayout.Row(12)
                    .AddChild(CreateButton(Words + "delivery.push-account", nameof(NotificationTestController.NotifyAccountTabsAsync), UIButtonVariant.Primary))
                    .AddChild(new LinkComponent()
                        .SetVerticalAlignment(UIAlignment.Center)
                        .SetTitle("demo.mechanisms.pages.user.sign-in")
                        .SetUrl("/screens/sign-in?returnUrl=%2Foverlays%2Fnotification%3Ftab%3Ddelivery")
                    )
                )
                .SetPlacement(1, 1, 24, 1)
            ),
            note: Words + "delivery.account-note",
            words: true
        );
}
