using System.Collections.Generic;
using DemoApp.Controllers.Base;
using DemoApp.Controllers.Contents.Status;
using DemoApp.Views.Base;

namespace DemoApp.Views.Contents.Status;

/// <summary>
/// One status and every property that can be bound to it; then the states a page stands in for, with as many ways on as each has.
/// </summary>
/// <remarks>The mark and the words are bound through <c>Mark</c> and <c>Words</c>, as the forbidden screen binds its own.</remarks>
internal sealed class StatusView : DemoComponentView, IUIViewDefinition
{
    private const string MainGroup = nameof(DemoStandardController.MainGroup);
    private const string StatusGroup = nameof(StatusController.StatusGroup);

    public static string ViewKey => "demo.contents.status";

    protected override string ComponentRoute => "/contents/status";
    protected override string Header => "demo.contents.status.header";
    protected override string HeaderDescription => "demo.contents.status.description";
    protected override (string Route, string Title)? ComposedIn => ("/screens/forbidden", "demo.screens.forbidden.header");

    protected override ContainerComponent CreatePreview()
        => DemoUI.CreatePreview(frame => frame.AddChild(CreateStatus()), contentMinHeight: 280);

    private static StatusComponent CreateStatus()
    {
        StatusComponent status = new(DemoIcons.Outline(DemoIcons.Search), UIColorStyle.Info);

        _ = status.Mark
            .BindIcon<StatusController>(static x => x.StatusGroup.Icon)
            .BindColor<StatusController>(static x => x.StatusGroup.Color);

        _ = status.Words
            .BindTitle<StatusController>(static x => x.StatusGroup.Title)
            .BindDescription<StatusController>(static x => x.StatusGroup.Description);

        return status
            .AddAction(UIButtons.Primary("Go to the home page").SetUrl("/"))
            .BindSpacing<StatusController>(static x => x.StatusGroup.Spacing)
            .BindStandard()
            .SetPlacement(1, 1, 24, 1);
    }

    protected override ContainerComponent CreateOptions()
        => DemoUI.CreateOptions(
            DemoUI.CreateOptionSection(MainGroup, "Standard"),
            DemoUI.CreateOptionSection(StatusGroup, "Status")
        );

    protected override IVisualComponent[] CreateExamples()
        => DemoUI.CreateColumns([CreateNotFoundGroup(), CreateFailureGroup()], [CreateRefusalGroup(), CreateSuccessGroup()]);

    protected override IReadOnlyList<DemoComponentTab> CreateExtraTabs()
        => [new DemoComponentTab("styles", "demo.tab.styles", [CreateToneAndDarkMatrixGroup()])];

    /// <summary>
    /// An address that leads nowhere: one way on, back to where the application starts.
    /// </summary>
    private static ContainerComponent CreateNotFoundGroup()
    {
        return DemoUI.CreateExample("Info status with primary action",
            new SurfaceComponent()
                .SetPadding(UIThickness.Uniform(20))
                .SetContent(UIPage.Status(
                    DemoIcons.Outline(DemoIcons.Search),
                    UIColorStyle.Info,
                    "This project is gone",
                    "It was deleted or moved; the address you followed points nowhere now.",
                    UIButtons.Primary("Go to the home page").SetUrl("/")
                ))
        );
    }

    /// <summary>
    /// A page the session may not open: the safe way back first, quiet, then the way through, in the brand's colour.
    /// </summary>
    private static ContainerComponent CreateRefusalGroup()
    {
        return DemoUI.CreateExample("Warning status with secondary & primary actions",
            new SurfaceComponent()
                .SetPadding(UIThickness.Uniform(20))
                .SetContent(UIPage.Status(
                    DemoIcons.Outline(DemoIcons.Lock),
                    UIColorStyle.Warning,
                    "Billing is for the owners",
                    "Ask one of the workspace's owners to open it for you, or sign in as one.",
                    UIButtons.Ghost("Back to the dashboard").SetUrl("/screens/admin"),
                    UIButtons.Primary("Sign in as someone else").SetUrl("/screens/sign-in")
                )),
            note: "The safe way on stands first and quiet; the one that changes something is the Primary after it."
        );
    }

    /// <summary>
    /// A failure the reader can do nothing about: no buttons, so no row under the words. Built on the component itself, without the preset.
    /// </summary>
    private static ContainerComponent CreateFailureGroup()
    {
        return DemoUI.CreateExample("Danger status without actions",
            new SurfaceComponent()
                .SetPadding(UIThickness.Uniform(20))
                .SetContent(new StatusComponent(DemoIcons.Outline(DemoIcons.Alert), UIColorStyle.Danger, "The report could not be built", "The warehouse did not answer in time. Nothing was lost; it is tried again in a minute.")),
            note: "new StatusComponent(icon, tone, title, line) is what UIPage.Status builds; AddAction adds a way on."
        );
    }

    /// <summary>
    /// A state that is good news: with no icon given the mark is the tone's own glyph.
    /// </summary>
    private static ContainerComponent CreateSuccessGroup()
    {
        return DemoUI.CreateExample("Success status with built-in glyph",
            new SurfaceComponent()
                .SetPadding(UIThickness.Uniform(20))
                .SetContent(UIPage.Status(
                    null,
                    UIColorStyle.Success,
                    "Your workspace is ready",
                    "Three projects and the team's invitations were copied from the old one.",
                    UIButtons.Primary("Open the workspace").SetUrl("/screens/settings")
                ))
        );
    }

    private static ContainerComponent CreateToneAndDarkMatrixGroup()
        => DemoUI.CreateExample("Semantic tone defaults & Dark-theme empty/error status",
            UILayout.Columns(16,
                new SurfaceComponent()
                    .SetSurface(UISurfaceStyle.Surface)
                    .SetPadding(UIThickness.Uniform(20))
                    .SetContent(new StatusComponent(DemoIcons.Outline(DemoIcons.Check), UIColorStyle.Primary, "Deployment complete", "All 12 replicas in eu-west are serving revision 2.5.0.")),
                DemoUI.CreateDarkIsland(UIPage.Status(
                    DemoIcons.Outline(DemoIcons.Shield),
                    UIColorStyle.Warning,
                    "Session expired",
                    "Re-authenticate to resume editing production firewall rules.",
                    UIButtons.Primary("Sign in").SetUrl("/screens/sign-in")
                ), padding: 20)
            ),
            columns: 24
        );
}
