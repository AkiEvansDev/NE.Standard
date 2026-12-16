using System.Collections.Generic;
using DemoApp.Controllers.Base;
using DemoApp.Controllers.Choices.Slider;
using DemoApp.Views.Base;

namespace DemoApp.Views.Choices.Slider;

/// <summary>
/// One slider and every property that can be bound to it, as one value and as a band of two; then a value whose place in a range matters
/// more than its digits, which is where it stops being a number input.
/// </summary>
/// <remarks>A slider has no field of its own; Min, Max and Step are validated with the value, so the rows bring it back inside.
/// <c>IsRange</c> is read once at render and has no row; the band is a second pane.</remarks>
internal sealed class SliderView : DemoComponentView, IUIViewDefinition
{
    private const string MainGroup = nameof(DemoStandardController.MainGroup);
    private const string ValueGroup = nameof(SliderController.ValueGroup);
    private const string BoundsGroup = nameof(SliderController.BoundsGroup);
    private const string TrackGroup = nameof(SliderController.TrackGroup);
    private const string LabelGroup = nameof(SliderController.LabelGroup);

    public static string ViewKey => "demo.choices.slider";

    protected override string ComponentRoute => "/choices/slider";
    protected override string Header => "demo.choices.slider.header";
    protected override string HeaderDescription => "demo.choices.slider.description";
    protected override (string Route, string Title)? ComposedIn => ("/screens/catalogue", "demo.nav.screens.catalogue");

    protected override ContainerComponent CreatePreview()
        => DemoUI.CreatePreview(220,
            ("One value", frame => frame.AddChild(Bind(new SliderComponent()))),
            ("A band: Value is the start, EndValue the end", frame => frame.AddChild(Bind(new SliderComponent()).SetIsRange()))
        );

    /// <summary>The same rows on both panes: <c>IsRange</c> is authoring-only, so the band is a second instance.</summary>
    private static SliderComponent Bind(SliderComponent slider)
        => slider
            .BindStandard()
            .BindValue<SliderController>(static x => x.ValueGroup.Value)
            .BindEndValue<SliderController>(static x => x.ValueGroup.EndValue)
            .BindMinDistance<SliderController>(static x => x.BoundsGroup.MinDistance)
            .BindMin<SliderController>(static x => x.BoundsGroup.Min)
            .BindMax<SliderController>(static x => x.BoundsGroup.Max)
            .BindStep<SliderController>(static x => x.BoundsGroup.Step)
            .BindIsReadOnly<SliderController>(static x => x.ValueGroup.IsReadOnly)
            .BindSize<SliderController>(static x => x.TrackGroup.Size)
            .BindOrientation<SliderController>(static x => x.TrackGroup.Orientation)
            .BindShowValue<SliderController>(static x => x.TrackGroup.ShowValue)
            .BindShowRange<SliderController>(static x => x.TrackGroup.ShowRange)
            .BindLabel(LabelGroup)
            .SetPlacement(1, 1, 24, 1);

    protected override ContainerComponent CreateOptions()
        => DemoUI.CreateOptions(
            DemoUI.CreateOptionSection(MainGroup, "Standard"),
            DemoUI.CreateOptionSection(ValueGroup, "Value", note: "EndValue is the band's upper handle; moving either handle past the other pushes the other out of its way."),
            DemoUI.CreateOptionSection(BoundsGroup, "Range & Step"),
            DemoUI.CreateOptionSection(TrackGroup, "Track"),
            DemoUI.CreateOptionSection(LabelGroup, "Label")
        );

    protected override IVisualComponent[] CreateExamples()
        => DemoUI.CreateColumns(
            [CreateUsesGroup(), CreateReadoutGroup(), CreateSyncedPairGroup()],
            [CreateBandGroup(), CreateStepGroup(), CreateAgainstNumberGroup()]
        );

    protected override IReadOnlyList<DemoComponentTab> CreateExtraTabs()
        => [new DemoComponentTab("styles", "demo.tab.styles", [CreateSizeAndThemeMatrixGroup()])];

    /// <summary>The jobs it is given: a share, a threshold, a limit with a unit at the end of its label, and a pair of levels upright.</summary>
    private static ContainerComponent CreateUsesGroup()
    {
        return DemoUI.CreateExample("Horizontal & vertical sliders",
            new SurfaceComponent()
                .SetContent(UILayout.Stack(16)
                    .AddChild(new SliderComponent()
                        .SetTitle("Traffic to the new release")
                        .SetIcon(DemoIcons.Navigation)
                        .SetRange(0, 100)
                        .SetStep(5)
                        .SetValue(25)
                        .SetShowValue()
                        .SetShowRange()
                    )
                    .AddChild(new SliderComponent()
                        .SetTitle("Alert when the error rate passes")
                        .SetIcon(DemoIcons.Alert)
                        .SetIconColor(UIThemeColor.FromStyle(UIColorStyle.Danger))
                        .SetRange(0, 10)
                        .SetStep(0.1m)
                        .SetValue(2.5m)
                        .SetShowValue()
                        .SetBadgeTitle("per cent")
                        .SetBadgeVariant(UIBadgeVariant.Info)
                    )
                    .AddChild(UILayout.Row(32)
                        .AddChild(new SliderComponent()
                            .SetTitle("Reads")
                            .SetOrientation(UIOrientation.Vertical)
                            .SetHeight(UILayoutLength.Absolute(140))
                            .SetRange(0, 100)
                            .SetValue(70)
                            .SetShowValue()
                        )
                        .AddChild(new SliderComponent()
                            .SetTitle("Writes")
                            .SetOrientation(UIOrientation.Vertical)
                            .SetHeight(UILayoutLength.Absolute(140))
                            .SetRange(0, 100)
                            .SetValue(30)
                            .SetShowValue()
                            .SetShowRange()
                        )
                    )
                ),
            note: "Upright, a slider takes a height rather than a width, which is the shape a level is read in."
        );
    }

    /// <summary>
    /// A band of two on one track: a price filter, a window of hours with a least length, and a size range read over the handles.
    /// </summary>
    private static ContainerComponent CreateBandGroup()
    {
        return DemoUI.CreateExample("Dual-thumb range slider",
            new SurfaceComponent()
                .SetContent(UILayout.Stack(16)
                    .AddChild(new SliderComponent()
                        .SetTitle("Price, € a month")
                        .SetIsRange()
                        .SetRange(0, 300)
                        .SetStep(10)
                        .SetValue(20)
                        .SetEndValue(80)
                        .SetShowValue()
                    )
                    .AddChild(new SliderComponent()
                        .SetTitle("Maintenance window, hours of the day — at least two")
                        .SetIsRange()
                        .SetRange(0, 24)
                        .SetStep(1)
                        .SetMinDistance(2)
                        .SetValue(1)
                        .SetEndValue(5)
                        .SetShowValue()
                        .SetShowRange()
                    )
                    .AddChild(new SliderComponent()
                        .SetTitle("Servers")
                        .SetIsRange()
                        .SetRange(1, 16)
                        .SetStep(1)
                        .SetValue(2)
                        .SetEndValue(8)
                        .SetShowRange()
                    )
                ),
            note: "`SetIsRange()`: two handles on one track, `Value` the start and `EndValue` the end, both bound two-way. A press on the track takes the nearer handle; neither passes the other, and `SetMinDistance` keeps them that far apart. The arrows, Page Up/Down, Home and End move the focused handle, and the server refuses an end written below the start as it refuses one outside `Min`/`Max`."
        );
    }

    /// <summary>
    /// The two readouts are independent; with the bounds printed, the value moves over the handle instead.
    /// </summary>
    private static ContainerComponent CreateReadoutGroup()
    {
        return DemoUI.CreateExample("Value & range readouts",
            new SurfaceComponent()
                .SetContent(UILayout.Stack(16)
                    .AddChild(new SliderComponent()
                        .SetTitle("Neither — a bare track")
                        .SetRange(0, 100)
                        .SetValue(40)
                    )
                    .AddChild(new SliderComponent()
                        .SetTitle("ShowRange — the ends of the track")
                        .SetRange(0, 100)
                        .SetValue(40)
                        .SetShowRange()
                    )
                    .AddChild(new SliderComponent()
                        .SetTitle("ShowValue — the reading, beside the track")
                        .SetRange(0, 100)
                        .SetValue(40)
                        .SetShowValue()
                    )
                    .AddChild(new SliderComponent()
                        .SetTitle("Both — the reading rides over the handle")
                        .SetRange(0, 100)
                        .SetValue(40)
                        .SetShowValue()
                        .SetShowRange()
                    )
                )
        );
    }

    /// <summary>
    /// <c>Step</c> is what the handle may land on; a coarse step is what makes a slider usable at all.
    /// </summary>
    private static ContainerComponent CreateStepGroup()
    {
        return DemoUI.CreateExample("Step increments",
            new SurfaceComponent()
                .SetContent(UILayout.Stack(16)
                    .AddChild(new SliderComponent()
                        .SetTitle("Step = 1")
                        .SetRange(0, 100)
                        .SetStep(1)
                        .SetValue(50)
                        .SetShowValue()
                    )
                    .AddChild(new SliderComponent()
                        .SetTitle("Step = 25 — quarters, and nothing between them")
                        .SetRange(0, 100)
                        .SetStep(25)
                        .SetValue(50)
                        .SetShowValue()
                    )
                    .AddChild(new SliderComponent()
                        .SetTitle("Step = 0.1 over a range of ten")
                        .SetRange(0, 10)
                        .SetStep(0.1m)
                        .SetValue(2.5m)
                        .SetShowValue()
                    )
                    .AddChild(new SliderComponent()
                        .SetTitle("Step = 0.05 over a unit share")
                        .SetRange(0, 1)
                        .SetStep(0.05m)
                        .SetValue(0.85m)
                        .SetShowValue()
                    )
                )
        );
    }

    /// <summary>
    /// The control this one is not: the same reading, put beside the field that spells it out.
    /// </summary>
    private static ContainerComponent CreateAgainstNumberGroup()
    {
        return DemoUI.CreateExample("Slider vs NumberInput",
            new SurfaceComponent()
                .SetContent(UILayout.Columns(24,
                    DemoUI.CreateLabelled("Slider — the share of traffic", new SliderComponent()
                        .SetTitle("Traffic to the new release")
                        .SetRange(0, 100)
                        .SetStep(5)
                        .SetValue(25)
                        .SetShowValue()
                        .SetShowRange()
                    ),
                    DemoUI.CreateLabelled("Number input — the exact percentage", new NumberInputComponent()
                        .SetTitle("Traffic to the new release")
                        .SetRange(0, 100)
                        .SetStep(5)
                        .SetValue(25)
                        .SetSuffixText("%")
                        .SetShowStepper()
                    )
                )),
            note: "Reach for the slider when **the position in the range** is the answer, and for the number input when **the digits** are."
        );
    }

    private static ContainerComponent CreateSyncedPairGroup()
        => DemoUI.CreateExample("Two-way synced Slider + NumberInput pair",
            new SurfaceComponent()
                .SetContent(UILayout.Columns(16,
                    new SliderComponent()
                        .SetTitle("Canary traffic weight")
                        .SetRange(0, 100)
                        .SetStep(5)
                        .SetShowValue()
                        .SetShowRange()
                        .BindValue<SyncedCanaryGroupContext>(static x => x.Share, UIBindingScope.Relative),
                    new NumberInputComponent()
                        .SetAppearance(UIInputAppearance.Outline)
                        .SetTitle("Exact percentage")
                        .SetRange(0, 100)
                        .SetStep(5)
                        .SetAllowDecimals(false)
                        .SetSuffixText("%")
                        .SetShowStepper()
                        .BindValue<SyncedCanaryGroupContext>(static x => x.Share, UIBindingScope.Relative)
                )),
            context: nameof(SliderController.SyncedGroup),
            note: "Both controls bind two-way to `Share`: drag the thumb for fast coarse sweeps or type/step an exact percentage."
        );

    private static ContainerComponent CreateSizeAndThemeMatrixGroup()
        => DemoUI.CreateExample("Size × single/range & dark-theme matrix",
            UILayout.Columns(24,
                UILayout.Stack(14,
                    new SliderComponent().SetSize(UISize.Small).SetTitle("Small · Single").SetRange(0, 100).SetValue(30).SetShowValue(),
                    new SliderComponent().SetSize(UISize.Medium).SetTitle("Medium · Single").SetRange(0, 100).SetValue(60).SetShowValue(),
                    new SliderComponent().SetSize(UISize.Large).SetTitle("Large · Range").SetIsRange().SetRange(0, 100).SetValue(20).SetEndValue(80).SetShowValue().SetShowRange()
                ),
                new SurfaceComponent()
                    .SetTheme(UIThemeMode.Dark)
                    .SetSurface(UISurfaceStyle.Background)
                    .SetPadding(UIThickness.Uniform(16))
                    .SetContent(UILayout.Stack(14,
                        UIText.Label("Dark theme island"),
                        new SliderComponent().SetTitle("Dark Single").SetRange(0, 100).SetValue(45).SetShowValue(),
                        new SliderComponent().SetTitle("Dark Range").SetIsRange().SetRange(0, 100).SetValue(25).SetEndValue(75).SetShowValue()
                    ))
            ),
            columns: 24
        );
}
