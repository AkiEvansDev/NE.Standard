using System.Collections.Generic;
using DemoApp.Controllers.Base;
using DemoApp.Controllers.Feedback.Spinner;
using DemoApp.Views.Base;

namespace DemoApp.Views.Feedback.Spinner;

/// <summary>
/// One waiting mark and every property that can be bound to it; then the three places a wait is shown, and the one question
/// that decides between them: how much of the screen is unusable while it lasts.
/// </summary>
/// <remarks>A spinner beside a word, a spinner instead of a region, and the case where a control draws its own. Whether to reach for a bar instead is decided by whether the work knows its own total: Progress's "known or not" shows that.</remarks>
internal sealed class SpinnerView : DemoComponentView, IUIViewDefinition
{
    private const string MainGroup = nameof(DemoStandardController.MainGroup);
    private const string SpinnerGroup = nameof(SpinnerController.SpinnerGroup);

    public static string ViewKey => "demo.feedback.spinner";

    protected override string ComponentRoute => "/feedback/spinner";
    protected override string Header => "demo.feedback.spinner.header";
    protected override string HeaderDescription => "demo.feedback.spinner.description";
    protected override (string Route, string Title)? ComposedIn => ("/mechanisms/commands", "demo.nav.mechanisms.commands");

    protected override ContainerComponent CreatePreview()
        => DemoUI.CreatePreview(frame => frame.AddChild(new SpinnerComponent()
            .BindStandard()
            .BindTitle<SpinnerController>(static x => x.SpinnerGroup.Title)
            .BindSize<SpinnerController>(static x => x.SpinnerGroup.Size)
            .BindColor<SpinnerController>(static x => x.SpinnerGroup.Color)
            .SetPlacement(1, 1, 24, 1)
        ));

    protected override ContainerComponent CreateOptions()
        => DemoUI.CreateOptions(
            DemoUI.CreateOptionSection(MainGroup, "Standard"),
            DemoUI.CreateOptionSection(SpinnerGroup, "Spinner")
        );

    protected override IVisualComponent[] CreateExamples()
        => DemoUI.CreateColumns([CreateAgainstLoadingGroup(), CreateLiveSwapGroup()], [CreateRegionGroup(), CreateInlineGroup()]);

    protected override IReadOnlyList<DemoComponentTab> CreateExtraTabs()
        => [new DemoComponentTab("styles", "demo.tab.styles", [CreateSizeAndToneMatrixGroup()])];

    /// <summary>
    /// The case for not reaching for this component: <c>Loading</c> draws the wait inside the control's own shape.
    /// </summary>
    private static ContainerComponent CreateAgainstLoadingGroup()
    {
        return DemoUI.CreateExample("Control Loading property vs standalone SpinnerComponent",
            new SurfaceComponent()
                .SetContent(UILayout.Stack(12)
                    .AddChild(UIText.Label("The control says it"))
                    .AddChild(new ButtonComponent()
                        .SetVariant(UIButtonVariant.Primary)
                        .SetLoading(true)
                        .SetIcon(DemoIcons.Outline(DemoIcons.Upload))
                        .SetTitle("Deploying")
                        .SetHorizontalAlignment(UIAlignment.Start)
                    )
                    .AddChild(new SeparatorComponent())
                    .AddChild(UIText.Label("Something beside it says it"))
                    .AddChild(new StackPanelComponent()
                        .SetOrientation(UIOrientation.Horizontal)
                        .SetSpacing(10)
                        .AddChild(new ButtonComponent()
                            .SetVariant(UIButtonVariant.Primary)
                            .SetEnabled(false)
                            .SetIcon(DemoIcons.Outline(DemoIcons.Upload))
                            .SetTitle("Deploy")
                        )
                        // Not Muted: a mark that says "wait" must not be the faintest thing on the row.
                        .AddChild(new SpinnerComponent()
                            .SetVerticalAlignment(UIAlignment.Center)
                        )
                    )
                ),
            note: "Prefer `SetLoading(true)` on buttons and controls so the indicator stays inside the trigger instead of adding a sibling spinner."
        );
    }

    /// <summary>
    /// Instead of a region: the panel and its shape are there, the content is not; the label keeps it from reading as a fault.
    /// </summary>
    private static ContainerComponent CreateRegionGroup()
    {
        return DemoUI.CreateExample("Centered region placeholder",
            new CardComponent()
                .SetSurface(UISurfaceStyle.Surface)
                .ConfigureDefaultHeader(header => header
                    .SetTitle("Deploys this week")
                    .SetDescription("Reading the last thirty days")
                )
                .SetContent(new ContainerComponent()
                    .SetMinHeight(UILayoutLength.Absolute(120))
                    .AddChild(new SpinnerComponent()
                        .SetTitle("Reading")
                        .SetSize(UISize.Large)
                        .SetColor(UIThemeColor.Muted)
                        .SetHorizontalAlignment(UIAlignment.Center)
                        .SetVerticalAlignment(UIAlignment.Center)
                    )
                )
        );
    }

    /// <summary>
    /// Beside a word: the smallest of the three, leaving everything round it readable.
    /// </summary>
    private static ContainerComponent CreateInlineGroup()
    {
        return DemoUI.CreateExample("Inline status spinner",
            new SurfaceComponent()
                .SetContent(UILayout.Stack(14)
                    .AddChild(new SpinnerComponent()
                        .SetTitle("Reading metrics")
                        .SetSize(UISize.Small)
                        .SetHorizontalAlignment(UIAlignment.Start)
                    )
                    .AddChild(new SeparatorComponent())
                    .AddChild(new SpinnerComponent()
                        .SetTitle("Checking five regions")
                        .SetColor(UIThemeColor.Muted)
                        .SetHorizontalAlignment(UIAlignment.Start)
                    )
                )
        );
    }

    private static ContainerComponent CreateLiveSwapGroup()
        => DemoUI.CreateExample("Live async region swap",
            new CardComponent()
                .SetSurface(UISurfaceStyle.Surface)
                .ConfigureDefaultHeader(header => header
                    .SetTitle("Fleet health summary")
                    .SetDescription("900 ms server refresh")
                )
                .SetHeaderAction(UIButtons.Ghost("Reload").SetSize(UISize.Small).OnClick(nameof(SpinnerController.ReloadMetricsAsync)))
                .SetContent(new ContainerComponent()
                    .SetMinHeight(UILayoutLength.Absolute(88))
                    .AddChild(new SpinnerComponent()
                        .SetTitle("Querying eu-west & us-east…")
                        .SetHorizontalAlignment(UIAlignment.Center)
                        .SetVerticalAlignment(UIAlignment.Center)
                        .BindVisibility<FetchRegionGroupContext>(static x => x.SpinnerVisibility, UIBindingScope.Relative)
                    )
                    .AddChild(new TextComponent()
                        .SetIcon(DemoIcons.Outline(DemoIcons.Check))
                        .SetIconColor(UIThemeColor.Success)
                        .BindTitle<FetchRegionGroupContext>(static x => x.Summary, UIBindingScope.Relative)
                        .AsBody()
                        .SetTitleWrap(true)
                        .SetVerticalAlignment(UIAlignment.Center)
                        .BindVisibility<FetchRegionGroupContext>(static x => x.DataVisibility, UIBindingScope.Relative)
                    )
                ),
            context: nameof(SpinnerController.FetchGroup),
            note: "Press Reload: the card keeps its min-height while swapping the loaded summary for a centered spinner."
        );

    private static ContainerComponent CreateSizeAndToneMatrixGroup()
        => DemoUI.CreateExample("Size × semantic color & loading style matrix",
            UILayout.Columns(24,
                new SurfaceComponent()
                    .SetContent(UILayout.Stack(14,
                        UIText.Label("Sizes (Small · Medium · Large)"),
                        UILayout.Row(20)
                            .AddChild(new SpinnerComponent().SetSize(UISize.Small).SetTitle("Small"))
                            .AddChild(new SpinnerComponent().SetSize(UISize.Medium).SetTitle("Medium"))
                            .AddChild(new SpinnerComponent().SetSize(UISize.Large).SetTitle("Large")),
                        new SeparatorComponent(),
                        UIText.Label("Semantic colors"),
                        UILayout.Row(16)
                            .AddChild(new SpinnerComponent().SetSize(UISize.Small).SetTitle("Primary").SetColor(UIThemeColor.Primary))
                            .AddChild(new SpinnerComponent().SetSize(UISize.Small).SetTitle("Info").SetColor(UIThemeColor.Info))
                            .AddChild(new SpinnerComponent().SetSize(UISize.Small).SetTitle("Success").SetColor(UIThemeColor.Success))
                            .AddChild(new SpinnerComponent().SetSize(UISize.Small).SetTitle("Warning").SetColor(UIThemeColor.Warning))
                    )),
                new SurfaceComponent()
                    .SetContent(UILayout.Stack(14,
                        UIText.Label("Control LoadingStyle (Ring vs Dots)"),
                        UILayout.Row(12)
                            .AddChild(UIButtons.Primary("Ring loading").SetLoading(true).SetLoadingStyle(UILoadingStyle.Ring))
                            .AddChild(UIButtons.Primary("Dots loading").SetLoading(true).SetLoadingStyle(UILoadingStyle.Dots)),
                        UILayout.Row(12)
                            .AddChild(UIButtons.Outline("Outline ring").SetLoading(true).SetLoadingStyle(UILoadingStyle.Ring))
                            .AddChild(UIButtons.Outline("Outline dots").SetLoading(true).SetLoadingStyle(UILoadingStyle.Dots))
                    ))
            ),
            columns: 24,
            note: "Standalone `SpinnerComponent` sizes and tones alongside `ButtonComponent.SetLoadingStyle` (`Ring` vs `Dots`)."
        );
}
